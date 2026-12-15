using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace datn.Models
{
    public class Chapter
    {
        [Key]
        public int ChapterId { get; set; }

        [Required(ErrorMessage = "Tên chương không được để trống")]
        [StringLength(255)]
        public string ChapterName { get; set; }

        public string Description { get; set; } 
        public int SubjectId { get; set; }
        [ForeignKey("SubjectId")]
        public virtual Subject Subject { get; set; }
        public virtual ICollection<Question> Questions { get; set; }
    }
}