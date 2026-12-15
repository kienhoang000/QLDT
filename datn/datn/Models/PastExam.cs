using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace datn.Models
{
    public class PastExam
    {
        [Key]
        public int PastExamId { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập tên/mã đề")]
        [StringLength(200)]
        [Display(Name = "Tên đề / Mã đề")]
        public string Title { get; set; }

        [Required(ErrorMessage = "Vui lòng nhập năm học")]
        [StringLength(50)]
        [Display(Name = "Năm học / Học kỳ")]
        public string AcademicYear { get; set; }
        [Display(Name = "Thời gian làm bài (Phút)")]
        public int DurationInMinutes { get; set; } = 60;
        [Display(Name = "Ngày tải lên")]
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        // ĐỀ NÀY THUỘC MÔN NÀO
        [Required]
        public int SubjectId { get; set; }
        [ForeignKey("SubjectId")]
        public virtual Subject Subject { get; set; }

        // AI LÀ NGƯỜI UPLOAD 
        public int? CreatedById { get; set; }
        [ForeignKey("CreatedById")]
        public virtual Account CreatedBy { get; set; }

        //  LIÊN KẾT ĐẾN BẢNG TRUNG GIAN (CHỨA CÂU HỎI) 
        public virtual ICollection<PastExamQuestion> PastExamQuestions { get; set; }
    }
}