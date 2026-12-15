using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace datn.Models
{
    public class Exam
    {
        [Key]
        public int ExamId { get; set; }

        [Required(ErrorMessage = "Tên đề thi không được trống")]
        [StringLength(250)]
        public string ExamName { get; set; }

        [Required]
        public int Duration { get; set; } // Thời gian làm bài (phút)

        // Định mức số lượng câu hỏi sẽ bốc ngẫu nhiên cho mỗi sinh viên
        [Display(Name = "Tổng số câu hỏi sinh ra")]
        public int? MaxTotalQuestions { get; set; } 

        [Display(Name = "Số câu tự luận (trong tổng số)")]
        public int? MaxEssayQuestions { get; set; } 

        public string? FilePath { get; set; } // Đường dẫn file trên server hoặc Cloudinary

        public bool IsPublished { get; set; } = false; 
        public DateTime? StartTime { get; set; } 
        public DateTime? EndTime { get; set; }  

        // Khóa ngoại nối tới Môn học
        public int SubjectId { get; set; }
        [ForeignKey("SubjectId")]
        public virtual Subject? Subject { get; set; }

        // Khóa ngoại nối tới Người tạo (Giáo viên)
        public int CreatedBy { get; set; }
        [ForeignKey("CreatedBy")]
        public virtual Account? Creator { get; set; }

        //Khóa ngoại liên kết sang bảng Lớp học phần
        public int? ClassId { get; set; }
        [ForeignKey("ClassId")]
        public virtual Class? Class { get; set; }

        // Mối quan hệ tới các bảng con
        public virtual ICollection<ExamDetail>? ExamDetails { get; set; }
        public virtual ICollection<ExamResult>? ExamResults { get; set; }
    }
}