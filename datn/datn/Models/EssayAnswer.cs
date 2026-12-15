using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace datn.Models
{
    public class EssayAnswer
    {
        [Key]
        public int EssayAnswerId { get; set; }

        public int ResultId { get; set; }
        [ForeignKey("ResultId")]
        public virtual ExamResult? ExamResult { get; set; }

        public int QuestionId { get; set; }
        [ForeignKey("QuestionId")]
        public virtual Question? Question { get; set; }

        public string? AnswerText { get; set; } // Bài làm chữ hoặc code của sinh viên

        public double? EssayScore { get; set; } // Điểm số cho riêng câu này (Giáo viên nhập)
    }
}