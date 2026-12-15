using System.ComponentModel.DataAnnotations;

namespace datn.Models
{
    public class Role
    {
        [Key]
        public int RoleId { get; set; }

        [Required(ErrorMessage = "Tên vai trò không được để trống")]
        [StringLength(50)]
        public string RoleName { get; set; } // Admin, Giáo viên, Học sinh

        
        public virtual ICollection<Account>? Accounts { get; set; }
    }
}