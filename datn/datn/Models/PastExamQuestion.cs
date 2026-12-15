using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace datn.Models
{
    public class PastExamQuestion
    {
        [Key]
        public int Id { get; set; }

        // Khóa ngoại trỏ về Đề thi cũ
        public int PastExamId { get; set; }
        [ForeignKey("PastExamId")]
        public virtual PastExam PastExam { get; set; }

        // Khóa ngoại trỏ về Câu hỏi trong Ngân hàng
        public int QuestionId { get; set; }
        [ForeignKey("QuestionId")]
        public virtual Question Question { get; set; }

        // Thứ tự của câu hỏi trong đề này (1, 2, 3, 4...)
        public int OrderIndex { get; set; }
    }
}