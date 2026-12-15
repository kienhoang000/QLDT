using System.ComponentModel.DataAnnotations;

namespace datn.Models
{
    public class Subject
    {
        [Key]
        public int SubjectId { get; set; }

        [Required(ErrorMessage = "Tên môn học không được trống")]
        [StringLength(100)]
        public string SubjectName { get; set; }

        public string? Description { get; set; }

        // Mối quan hệ
        public virtual ICollection<Question>? Questions { get; set; }
        public virtual ICollection<Exam>? Exams { get; set; }
    }
}