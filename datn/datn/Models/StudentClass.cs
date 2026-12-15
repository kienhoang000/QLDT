using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace datn.Models
{
    [Table("StudentClass")] 
    public class StudentClass
    {
        

        public int StudentId { get; set; }

        [ForeignKey("StudentId")]
        public virtual Account? Student { get; set; }

        public int ClassId { get; set; }

        [ForeignKey("ClassId")]
        public virtual Class? Class { get; set; }
    }
}