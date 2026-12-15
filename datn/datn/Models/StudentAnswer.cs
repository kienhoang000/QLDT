using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace datn.Models
{
    [Table("StudentAnswers")]
    public class StudentAnswer
    {
        [Key]
        public int StudentAnswerId { get; set; }

        public int ResultId { get; set; }
        [ForeignKey("ResultId")]
        public virtual ExamResult? ExamResult { get; set; }

        public int QuestionId { get; set; }
        [ForeignKey("QuestionId")]
        public virtual Question? Question { get; set; }

        public int OptionId { get; set; } // ID của cái đáp án (A, B, C, D) mà sinh viên đã tick
        [ForeignKey("OptionId")]
        public virtual QuestionOption? QuestionOption { get; set; }
    }
}