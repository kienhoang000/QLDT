using System.ComponentModel.DataAnnotations;

namespace datn.Models
{
    public class User
    {
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "Tên đăng nhập không được để trống")]
        public string Username { get; set; }

        [Required]
        public string PasswordHash { get; set; } // Mật khẩu đã mã hóa bảo mật

        [Required]
        public string FullName { get; set; }

        [Required]
        public string Role { get; set; } // "Admin", "Teacher", hoặc "Student"
    }
}