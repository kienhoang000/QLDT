using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace datn.Models
{
    public class Question
    {
        [Key]
        public int QuestionId { get; set; }

        [Required(ErrorMessage = "Nội dung câu hỏi không được trống")]
        public string Content { get; set; }

        [Required]
        public string Level { get; set; } 
        [Required]
        public string QuestionType { get; set; } // Trắc nghiệm hoặc Tự luận

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        // Thêm đoạn này vào bên trong class Question
        public int? ChapterId { get; set; }
        [ForeignKey("ChapterId")]
        public virtual Chapter Chapter { get; set; }

        // Khóa ngoại nối tới Môn học
        public int SubjectId { get; set; }
        [ForeignKey("SubjectId")]
        public virtual Subject? Subject { get; set; }

        // Khóa ngoại nối tới Người tạo (Giáo viên)
        public int CreatedBy { get; set; }
        [ForeignKey("CreatedBy")]
        public virtual Account? Creator { get; set; }

        // Mối quan hệ tới các bảng con
        public virtual ICollection<QuestionOption>? QuestionOptions { get; set; }
        public virtual ICollection<ExamDetail>? ExamDetails { get; set; }
    }
}