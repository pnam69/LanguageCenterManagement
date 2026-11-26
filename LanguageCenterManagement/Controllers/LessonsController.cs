using LanguageCenterManagement.Data;
using LanguageCenterManagement.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace LanguageCenterManagement.Controllers
{
    [Authorize(Roles = "Admin,Teacher")]
    public class LessonsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public LessonsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: Lessons
        public async Task<IActionResult> Index(string? searchString, int? courseId)
        {
            var lessons = _context.Lessons
                .Include(l => l.Course)
                .Include(l => l.ListeningContent)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchString))
            {
                lessons = lessons.Where(l =>
                    l.LessonTitle.Contains(searchString) ||
                    (l.Description != null && l.Description.Contains(searchString)));
            }

            if (courseId.HasValue)
            {
                lessons = lessons.Where(l => l.CourseId == courseId.Value);
            }

            ViewData["SearchString"] = searchString;
            ViewData["CourseId"] = courseId;

            ViewBag.Courses = new SelectList(
                await _context.Courses.ToListAsync(),
                "CourseId",
                "CourseName",
                courseId
            );

            return View(await lessons
                .OrderBy(l => l.CourseId)
                .ThenBy(l => l.LessonOrder)
                .ToListAsync());
        }

        // GET: Lessons/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
                return NotFound();

            var lesson = await _context.Lessons
                .Include(l => l.Course)
                .Include(l => l.ListeningContent)
                .FirstOrDefaultAsync(l => l.LessonId == id);

            if (lesson == null)
                return NotFound();

            return View(lesson);
        }

        // GET: Lessons/Create
        public async Task<IActionResult> Create()
        {
            await LoadCourses();
            await LoadListeningContents();

            return View();
        }

        // POST: Lessons/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Lesson lesson)
        {
            bool courseExists = await _context.Courses
                .AnyAsync(c => c.CourseId == lesson.CourseId);

            if (!courseExists)
            {
                ModelState.AddModelError(
                    nameof(lesson.CourseId),
                    "Please select a valid course."
                );
            }
            else
            {
                bool duplicateOrder = await _context.Lessons.AnyAsync(l =>
                    l.CourseId == lesson.CourseId &&
                    l.LessonOrder == lesson.LessonOrder);

                if (duplicateOrder)
                {
                    ModelState.AddModelError(
                        nameof(lesson.LessonOrder),
                        "This lesson order is already used in the selected course."
                    );
                }
            }

            if (lesson.ListeningContentId.HasValue)
            {
                bool listeningContentExists =
                    await _context.ListeningContents.AnyAsync(x =>
                        x.ListeningContentId == lesson.ListeningContentId.Value);

                if (!listeningContentExists)
                {
                    ModelState.AddModelError(
                        nameof(lesson.ListeningContentId),
                        "Selected listening content does not exist."
                    );
                }
            }

            if (ModelState.IsValid)
            {
                _context.Lessons.Add(lesson);
                await _context.SaveChangesAsync();

                return RedirectToAction(nameof(Index));
            }

            await LoadCourses(lesson.CourseId);
            await LoadListeningContents(lesson.ListeningContentId);

            return View(lesson);
        }

        // GET: Lessons/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
                return NotFound();

            var lesson = await _context.Lessons.FindAsync(id);

            if (lesson == null)
                return NotFound();

            await LoadCourses(lesson.CourseId);
            await LoadListeningContents(lesson.ListeningContentId);

            return View(lesson);
        }

        // POST: Lessons/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Lesson lesson)
        {
            if (id != lesson.LessonId)
                return NotFound();

            bool courseExists = await _context.Courses
                .AnyAsync(c => c.CourseId == lesson.CourseId);

            if (!courseExists)
            {
                ModelState.AddModelError(
                    nameof(lesson.CourseId),
                    "Please select a valid course."
                );
            }
            else
            {
                bool duplicateOrder = await _context.Lessons.AnyAsync(l =>
                    l.CourseId == lesson.CourseId &&
                    l.LessonOrder == lesson.LessonOrder &&
                    l.LessonId != lesson.LessonId);

                if (duplicateOrder)
                {
                    ModelState.AddModelError(
                        nameof(lesson.LessonOrder),
                        "This lesson order is already used in the selected course."
                    );
                }
            }

            if (lesson.ListeningContentId.HasValue)
            {
                bool listeningContentExists =
                    await _context.ListeningContents.AnyAsync(x =>
                        x.ListeningContentId == lesson.ListeningContentId.Value);

                if (!listeningContentExists)
                {
                    ModelState.AddModelError(
                        nameof(lesson.ListeningContentId),
                        "Selected listening content does not exist."
                    );
                }
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(lesson);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!await _context.Lessons.AnyAsync(
                        l => l.LessonId == lesson.LessonId))
                    {
                        return NotFound();
                    }

                    throw;
                }

                return RedirectToAction(nameof(Index));
            }

            await LoadCourses(lesson.CourseId);
            await LoadListeningContents(lesson.ListeningContentId);

            return View(lesson);
        }

        // GET: Lessons/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
                return NotFound();

            var lesson = await _context.Lessons
                .Include(l => l.Course)
                .Include(l => l.ListeningContent)
                .FirstOrDefaultAsync(l => l.LessonId == id);

            if (lesson == null)
                return NotFound();

            return View(lesson);
        }

        // POST: Lessons/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var lesson = await _context.Lessons.FindAsync(id);

            if (lesson != null)
            {
                _context.Lessons.Remove(lesson);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Index));
        }

        private async Task LoadListeningContents(int? selectedId = null)
        {
            ViewBag.ListeningContents = new SelectList(
                await _context.ListeningContents
                    .OrderBy(x => x.Title)
                    .ToListAsync(),
                "ListeningContentId",
                "Title",
                selectedId
            );
        }

        private async Task LoadCourses(int? selectedCourseId = null)
        {
            ViewBag.CourseId = new SelectList(
                await _context.Courses.ToListAsync(),
                "CourseId",
                "CourseName",
                selectedCourseId
            );
        }
    }
}
