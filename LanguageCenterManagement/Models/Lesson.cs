using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace LanguageCenterManagement.Models
{
    public class Lesson
    {
        public int LessonId { get; set; }

        [Required]
        [StringLength(200)]
        public string LessonTitle { get; set; } = string.Empty;

        [StringLength(1000)]
        public string? Description { get; set; }

        [Required]
        public string Content { get; set; } = string.Empty;

        [Range(1, int.MaxValue)]
        public int LessonOrder { get; set; } = 1;

        [Required]
        public int CourseId { get; set; }

        [ForeignKey(nameof(CourseId))]
        public Course? Course { get; set; }
        //[StringLength(500)]
        //public string? AudioUrl { get; set; }

        //[StringLength(200)]
        //public string? AudioTitle { get; set; }
        public int? ListeningContentId { get; set; }

        [ForeignKey(nameof(ListeningContentId))]
        public ListeningContent? ListeningContent { get; set; }
    }
}
