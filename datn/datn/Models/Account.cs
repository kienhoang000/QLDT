using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace datn.Models
{
    public class Account
    {
        [Key]
        public int AccountId { get; set; }

        [Required(ErrorMessage = "Tên đăng nhập không được trống")]
        [StringLength(50)]
        public string Username { get; set; }

        [Required]
        public string PasswordHash { get; set; }

        [Required(ErrorMessage = "Họ tên không được trống")]
        [StringLength(100)]
        public string FullName { get; set; }

        [EmailAddress(ErrorMessage = "Email không đúng định dạng")]
        [StringLength(100)]
        public string? Email { get; set; }

        public bool IsActive { get; set; } = true;
        [StringLength(10)]
        public string? ResetToken { get; set; } // Chứa mã OTP 6 số
        public DateTime? ResetTokenExpiry { get; set; } // Hạn sử dụng của mã OTP

        // Ép EF Core hiểu danh sách này nối với thuộc tính "Student" bên bảng StudentClass
        [InverseProperty("Student")]
        public virtual ICollection<StudentClass>? StudentClasses { get; set; }

        // Ép EF Core hiểu danh sách này nối với thuộc tính "Teacher" bên bảng TeacherClass
        [InverseProperty("Teacher")]
        public virtual ICollection<TeacherClass>? TeacherClasses { get; set; }

        public int RoleId { get; set; }
        [ForeignKey("RoleId")]
        public virtual Role? Role { get; set; }

        [InverseProperty("Creator")]
        public virtual ICollection<Question>? Questions { get; set; }

        [InverseProperty("Creator")]
        public virtual ICollection<Exam>? Exams { get; set; }

        [InverseProperty("Student")]
        public virtual ICollection<ExamResult>? ExamResults { get; set; }
    }
}