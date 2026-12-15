using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace datn.Models
{
    public class TeacherClass
    {
        [Key]
        public int Id { get; set; }

        // 1. Khóa ngoại liên kết tới Giáo viên
        public int TeacherId { get; set; }
        [ForeignKey("TeacherId")]
        public virtual Account? Teacher { get; set; }

        // 2. Khóa ngoại liên kết tới Lớp học
        public int ClassId { get; set; }
        [ForeignKey("ClassId")]
        public virtual Class? Class { get; set; }

        // 3. Khóa ngoại liên kết tới Môn học 
        public int SubjectId { get; set; }
        [ForeignKey("SubjectId")]
        public virtual Subject? Subject { get; set; }
    }
}