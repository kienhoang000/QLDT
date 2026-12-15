using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace datn.Models
{
    public class QuestionOption
    {
        [Key]
        public int OptionId { get; set; }

        [Required(ErrorMessage = "Nội dung phương án không được trống")]
        public string OptionText { get; set; }

        [Required]
        public bool IsCorrect { get; set; } 

        // Khóa ngoại nối tới Câu hỏi
        public int QuestionId { get; set; }
        [ForeignKey("QuestionId")]
        public virtual Question? Question { get; set; }
    }
}