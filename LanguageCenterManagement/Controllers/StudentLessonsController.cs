using LanguageCenterManagement.Data;
using LanguageCenterManagement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using LanguageCenterManagement.Services.Ai;

namespace LanguageCenterManagement.Controllers
{
    [Authorize(Roles = "Student")]
    public class StudentLessonsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly AiChatService _aiChatService;

        public StudentLessonsController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            AiChatService aiChatService)
        {
            _context = context;
            _userManager = userManager;
            _aiChatService = aiChatService;
        }

        private async Task<int?> GetStudentIdAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            return user?.StudentId;
        }

        private async Task<List<int>> GetEnrolledCourseIdsAsync(int studentId)
        {
            return await _context.Enrollments
                .Where(e =>
                    e.StudentId == studentId &&
                    e.Status != "Cancelled")
                .Select(e => e.Class.CourseId)
                .Distinct()
                .ToListAsync();
        }

        private async Task<bool> CanAccessLessonAsync(
            int lessonId,
            int studentId)
        {
            return await _context.Lessons.AnyAsync(l =>
                l.LessonId == lessonId &&
                _context.Enrollments.Any(e =>
                    e.StudentId == studentId &&
                    e.Status != "Cancelled" &&
                    e.Class.CourseId == l.CourseId));
        }

        // GET: StudentLessons
        public async Task<IActionResult> Index()
        {
            var studentId = await GetStudentIdAsync();

            if (studentId == null)
                return Forbid();

            var courseIds = await GetEnrolledCourseIdsAsync(studentId.Value);

            var lessons = await _context.Lessons
                .Include(l => l.Course)
                .Where(l => courseIds.Contains(l.CourseId))
                .OrderBy(l => l.CourseId)
                .ThenBy(l => l.LessonOrder)
                .ToListAsync();

            var lessonIds = lessons.Select(l => l.LessonId).ToList();

            var progress = await _context.LessonProgresses
                .Where(p =>
                    p.StudentId == studentId.Value &&
                    lessonIds.Contains(p.LessonId))
                .ToListAsync();

            ViewBag.CompletedLessonIds = progress
                .Where(p => p.IsCompleted)
                .Select(p => p.LessonId)
                .ToHashSet();

            return View(lessons);
        }

        // GET: StudentLessons/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            var studentId = await GetStudentIdAsync();

            if (studentId == null)
                return Forbid();

            var lesson = await _context.Lessons
                .Include(l => l.Course)
                .Include(l => l.ListeningContent)
                .FirstOrDefaultAsync(l => l.LessonId == id);

            if (lesson == null)
                return NotFound();

            if (!await CanAccessLessonAsync(id.Value, studentId.Value))
                return Forbid();

            var now = DateTime.UtcNow;

            var progress = await _context.LessonProgresses
                .FirstOrDefaultAsync(p =>
                    p.StudentId == studentId.Value &&
                    p.LessonId == id.Value);

            if (progress == null)
            {
                progress = new LessonProgress
                {
                    StudentId = studentId.Value,
                    LessonId = id.Value,
                    StartedAt = now,
                    LastAccessedAt = now
                };

                _context.LessonProgresses.Add(progress);
            }
            else
            {
                progress.LastAccessedAt = now;
            }

            await _context.SaveChangesAsync();

            ViewBag.IsCompleted = progress.IsCompleted;

            return View(lesson);
        }

        // POST: StudentLessons/MarkCompleted/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkCompleted(int id)
        {
            var studentId = await GetStudentIdAsync();

            if (studentId == null)
                return Forbid();

            if (!await CanAccessLessonAsync(id, studentId.Value))
                return NotFound();

            var now = DateTime.UtcNow;

            var progress = await _context.LessonProgresses
                .FirstOrDefaultAsync(p =>
                    p.StudentId == studentId.Value &&
                    p.LessonId == id);

            if (progress == null)
            {
                progress = new LessonProgress
                {
                    StudentId = studentId.Value,
                    LessonId = id,
                    StartedAt = now
                };

                _context.LessonProgresses.Add(progress);
            }

            progress.IsCompleted = true;
            progress.CompletedAt = now;
            progress.LastAccessedAt = now;

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Lesson marked as completed.";

            return RedirectToAction(nameof(Details), new { id });
        }

        // POST: StudentLessons/Reopen/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reopen(int id)
        {
            var studentId = await GetStudentIdAsync();

            if (studentId == null)
                return Forbid();

            if (!await CanAccessLessonAsync(id, studentId.Value))
                return NotFound();

            var progress = await _context.LessonProgresses
                .FirstOrDefaultAsync(p =>
                    p.StudentId == studentId.Value &&
                    p.LessonId == id);

            if (progress != null)
            {
                progress.IsCompleted = false;
                progress.CompletedAt = null;
                progress.LastAccessedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();
            }

            TempData["SuccessMessage"] = "Lesson moved back to in progress.";

            return RedirectToAction(nameof(Details), new { id });
        }

        // POST: StudentLessons/AskTutor
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AskTutor(
            [FromBody] LessonTutorRequest request)
        {
            if (request == null ||
                request.LessonId <= 0 ||
                string.IsNullOrWhiteSpace(request.Message))
            {
                return BadRequest(new { error = "Please enter a question." });
            }

            if (request.Message.Length > 1500)
            {
                return BadRequest(new { error = "Your question is too long." });
            }

            var studentId = await GetStudentIdAsync();

            if (studentId == null)
                return Forbid();

            // Verify that this student is enrolled in the lesson's course.
            var lesson = await _context.Lessons
                .Include(l => l.Course)
                .Include(l => l.ListeningContent)
                .FirstOrDefaultAsync(l =>
                    l.LessonId == request.LessonId &&
                    _context.Enrollments.Any(e =>
                        e.StudentId == studentId.Value &&
                        e.Status != "Cancelled" &&
                        e.Class.CourseId == l.CourseId));

            if (lesson == null)
                return NotFound(new { error = "Lesson not found or access denied." });

            var contextParts = new List<string>
            {
                $"Course: {lesson.Course?.CourseName}",
                $"Lesson: {lesson.LessonTitle}",
                $"Description: {lesson.Description}",
                $"Lesson content:\n{lesson.Content}"
            };

            if (lesson.ListeningContent != null)
            {
                contextParts.Add(
                    $"Listening material: {lesson.ListeningContent.Title}");

                if (!string.IsNullOrWhiteSpace(
                    lesson.ListeningContent.Transcript))
                {
                    contextParts.Add(
                        $"Listening transcript:\n{lesson.ListeningContent.Transcript}");
                }
            }

            var learningContext = string.Join("\n\n", contextParts);

            if (learningContext.Length > 12000)
                learningContext = learningContext[..12000];

            var history = (request.History ?? new List<ChatMessage>())
                .Where(m =>
                    m != null &&
                    (m.Role == "user" || m.Role == "assistant") &&
                    !string.IsNullOrWhiteSpace(m.Content))
                .TakeLast(6)
                .Select(m => new ChatMessage
                {
                    Role = m.Role,
                    Content = m.Content.Length > 1500
                        ? m.Content[..1500]
                        : m.Content
                })
                .ToList();

            try
            {
                var reply = await _aiChatService.ReplyAsync(
                    history,
                    request.Message,
                    learningContext,
                    HttpContext.RequestAborted);

                return Ok(new { reply });
            }
            catch (TimeoutException)
            {
                return StatusCode(504, new
                {
                    error = "The AI tutor took too long to respond. Please try again."
                });
            }
            catch (InvalidOperationException)
            {
                return StatusCode(503, new
                {
                    error = "AI tutor unavailable. Check that Ollama is running."
                });
            }
        }
    }

    public class LessonTutorRequest
    {
        public int LessonId { get; set; }

        public string Message { get; set; } = string.Empty;

        public List<ChatMessage> History { get; set; } = new();
    }
}
