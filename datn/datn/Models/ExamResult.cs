using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace datn.Models
{
    [Table("ExamResults")]
    public class ExamResult
    {
        [Key]
        public int ResultId { get; set; }

        public double Score { get; set; }

        public double ObjectiveScore { get; set; }

        public DateTime StartTime { get; set; } = DateTime.Now;

        public DateTime? SubmitTime { get; set; }

        public int AccountId { get; set; }

        [ForeignKey("AccountId")]
        public virtual Account? Student { get; set; }

        public int ExamId { get; set; }

        [ForeignKey("ExamId")]
        public virtual Exam? Exam { get; set; }
        public int TabSwitchCount { get; set; } = 0;
    }
}