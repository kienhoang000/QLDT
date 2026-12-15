using Microsoft.EntityFrameworkCore;
using datn.Models;

namespace datn.Data
{
    public class ApplicationDbContext : DbContext
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        // Đăng ký toàn bộ các bảng dữ liệu vào hệ thống (Mô hình tín chỉ hệ thống)
        public DbSet<Role> Roles { get; set; }
        public DbSet<Account> Accounts { get; set; }
        public DbSet<Class> Class { get; set; }
        public DbSet<TeacherClass> TeacherClass { get; set; }
        public DbSet<StudentClass> StudentClass { get; set; }
        public DbSet<Subject> Subjects { get; set; }
        public DbSet<Question> Questions { get; set; }
        public DbSet<QuestionOption> QuestionOptions { get; set; }
        public DbSet<Exam> Exams { get; set; }
        public DbSet<ExamDetail> ExamDetails { get; set; }
        public DbSet<ExamResult> ExamResults { get; set; }
        public DbSet<EssayAnswer> EssayAnswers { get; set; }
        public DbSet<PastExam> PastExams { get; set; }
        public DbSet<PastExamQuestion> PastExamQuestions { get; set; }
        public DbSet<Chapter> Chapters { get; set; }
        public DbSet<StudentAnswer> StudentAnswers { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Chỉ định rõ ràng tên bảng ánh xạ dưới SQL Server để tránh EF tự thêm chữ 's'
            modelBuilder.Entity<Class>().ToTable("Class");
            modelBuilder.Entity<TeacherClass>().ToTable("TeacherClass");
            modelBuilder.Entity<StudentClass>().ToTable("StudentClass");

            // ===========================================================================
            // CẤU HÌNH KHÓA CHÍNH PHỨC HỢP CHO BẢNG TRUNG GIAN STUDENTCLASS
            // ===========================================================================
            modelBuilder.Entity<StudentClass>()
                 .HasKey(sc => new { sc.StudentId, sc.ClassId });

            modelBuilder.Entity<StudentClass>()
                .HasOne(sc => sc.Student)
                .WithMany(a => a.StudentClasses)
                .HasForeignKey(sc => sc.StudentId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<StudentClass>()
                .HasOne(sc => sc.Class)
                .WithMany(c => c.StudentClasses)
                .HasForeignKey(sc => sc.ClassId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TeacherClass>()
                .HasOne(tc => tc.Teacher)
                .WithMany(a => a.TeacherClasses)
                .HasForeignKey(tc => tc.TeacherId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<TeacherClass>()
                .HasOne(tc => tc.Class)
                .WithMany(c => c.TeacherClasses)
                .HasForeignKey(tc => tc.ClassId)
                .OnDelete(DeleteBehavior.Cascade);

            // ===========================================================================
            // CẤU HÌNH RÀNG BUỘC TOÀN VẸN VÀ CHẶN XÓA VÒNG (RESTRICT/NO ACTION)
            // ===========================================================================

            // 1. Ngăn xóa vòng từ Account -> Question
            modelBuilder.Entity<Question>()
                .HasOne(q => q.Creator)
                .WithMany(a => a.Questions)
                .HasForeignKey(q => q.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);

            // 2. Ngăn xóa vòng từ Account -> Exam
            modelBuilder.Entity<Exam>()
                .HasOne(e => e.Creator)
                .WithMany(a => a.Exams)
                .HasForeignKey(e => e.CreatedBy)
                .OnDelete(DeleteBehavior.Restrict);

            // 3. Ngăn xóa vòng tại bảng trung gian ExamDetails cấu trúc Đề thi
            modelBuilder.Entity<ExamDetail>()
                .HasOne(ed => ed.Exam)
                .WithMany(e => e.ExamDetails)
                .HasForeignKey(ed => ed.ExamId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ExamDetail>()
                .HasOne(ed => ed.Question)
                .WithMany(q => q.ExamDetails)
                .HasForeignKey(ed => ed.QuestionId)
                .OnDelete(DeleteBehavior.Restrict);

            // 4. Ngăn xóa vòng tại bảng trung gian PastExamQuestions để fix lỗi
            modelBuilder.Entity<PastExamQuestion>()
                .HasOne(pq => pq.Question)
                .WithMany()
                .HasForeignKey(pq => pq.QuestionId)
                .OnDelete(DeleteBehavior.Restrict);

            // 🌟 5. NGĂN XÓA VÒNG TẠI BẢNG LƯU VẾT ĐÁP ÁN (FIX LỖI CASCADE PATH)
            modelBuilder.Entity<StudentAnswer>()
                .HasOne(sa => sa.Question)
                .WithMany()
                .HasForeignKey(sa => sa.QuestionId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<StudentAnswer>()
                .HasOne(sa => sa.QuestionOption)
                .WithMany()
                .HasForeignKey(sa => sa.OptionId)
                .OnDelete(DeleteBehavior.Restrict);
            

            // ===========================================================================
            // KHỞI TẠO DỮ LIỆU ĐỊNH DANH GỐC (DATA SEEDING)
            // ===========================================================================
            modelBuilder.Entity<Role>().HasData(
                new Role { RoleId = 1, RoleName = "Admin" },
                new Role { RoleId = 2, RoleName = "Teacher" },
                new Role { RoleId = 3, RoleName = "Student" }
            );
            modelBuilder.Entity<Chapter>()
                .HasIndex(c => new { c.SubjectId, c.ChapterName })
                .IsUnique();
            // Thêm đoạn này vào cuối hàm OnModelCreating (ngay trước dấu đóng ngoặc } của hàm)
            modelBuilder.Entity<ExamResult>(entity =>
            {
                entity.ToTable("ExamResults");

                // Khai báo khóa chính là ResultId
                entity.HasKey(e => e.ResultId);
                entity.Property(e => e.ResultId).HasColumnName("ResultId");

                // Ép buộc mapping tên cột chính xác tuyệt đối, tránh lỗi EndTime và StartTime
                entity.Property(e => e.StartTime).HasColumnName("StartTime");
                entity.Property(e => e.SubmitTime).HasColumnName("SubmitTime");
            });
        }
    }
}