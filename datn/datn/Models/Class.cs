using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace datn.Models
{
    public class Class
    {
        [Key]
        public int ClassId { get; set; }

        [Required(ErrorMessage = "Tên lớp không được để trống")]
        [StringLength(100)]
        public string ClassName { get; set; } = string.Empty;
        [StringLength(50)]
        public string AcademicYear { get; set; } = string.Empty;

        //Ép EF Core hiểu danh sách này nối với thuộc tính "Class" bên bảng StudentClass
        [InverseProperty("Class")]
        public virtual ICollection<StudentClass>? StudentClasses { get; set; }

        [InverseProperty("Class")]
        public virtual ICollection<TeacherClass>? TeacherClasses { get; set; }
    }
}