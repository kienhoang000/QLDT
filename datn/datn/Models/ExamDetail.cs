using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace datn.Models
{
    public class ExamDetail
    {
        [Key]
        public int Id { get; set; }

        public int QuestionOrder { get; set; }
        public double MaxScore { get; set; }
        // Khóa ngoại nối tới Đề thi
        public int ExamId { get; set; }
        [ForeignKey("ExamId")]
        public virtual Exam? Exam { get; set; }

        // Khóa ngoại nối tới Câu hỏi
        public int QuestionId { get; set; }
        [ForeignKey("QuestionId")]
        public virtual Question? Question { get; set; }
    }
}