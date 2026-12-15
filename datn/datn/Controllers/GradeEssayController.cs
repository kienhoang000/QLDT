using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using datn.Data;
using datn.Models;

namespace datn.Controllers
{
    [Authorize(Roles = "Admin,Teacher")]
    public class GradeEssayController : Controller
    {
        private readonly ApplicationDbContext _context;

        public GradeEssayController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. TRANG DANH SÁCH BÀI THI: LỌC THEO MA TRẬN LỚP HỌC PHẦN + MÔN HỌC ĐƯỢC PHÂN CÔNG
        public async Task<IActionResult> Index()
        {
            var currentUsername = User.Identity?.Name;
            var currentUser = await _context.Accounts.FirstOrDefaultAsync(a => a.Username == currentUsername);
            if (currentUser == null) return Unauthorized();

            var query = _context.ExamResults
                .Include(r => r.Student)
                .Include(r => r.Exam)
                    .ThenInclude(e => e!.Subject)
                .OrderByDescending(r => r.SubmitTime)
                .AsQueryable();

            List<ExamResult> results;

            // Nếu người đăng nhập là Giáo viên (Teacher), áp dụng bộ lọc kép tín chỉ
            if (User.IsInRole("Teacher"))
            {
                // Lấy danh sách các tổ hợp (Lớp học phần + Môn học) giáo viên này được phân công phụ trách
                var managedAssignments = await _context.TeacherClass
                    .Where(tc => tc.TeacherId == currentUser.AccountId)
                    .Select(tc => new { tc.ClassId, tc.SubjectId })
                    .ToListAsync();

                // Lấy danh sách ID các lớp học mà giáo viên này quản lý để truy vấn nhanh dưới DB
                var managedClassIds = managedAssignments.Select(ma => ma.ClassId).ToList();

                // Tìm các sinh viên thuộc các lớp học phần này thông qua bảng trung gian StudentClass
                var studentIdsInClasses = await _context.StudentClass
                    .Where(sc => managedClassIds.Contains(sc.ClassId))
                    .Select(sc => sc.StudentId)
                    .ToListAsync();

                // Lọc danh sách bài thi trực tiếp dưới Database để tối ưu hiệu năng thay vì kéo In-memory
                var filteredQuery = query.Where(r => studentIdsInClasses.Contains(r.AccountId));
                var rawResults = await filteredQuery.ToListAsync();

                // Kiểm tra điều kiện ràng buộc môn học phần khớp với đề thi
                results = rawResults
                    .Where(r => r.Exam != null && managedAssignments.Any(ma => ma.SubjectId == r.Exam.SubjectId))
                    .ToList();
            }
            else
            {
                // Nếu là Admin, lấy toàn bộ danh sách trực tiếp bất đồng bộ từ DB
                results = await query.ToListAsync();
            }

            return View(results);
        }

        
        // 2. TRANG CHI TIẾT ĐỂ GIÁO VIÊN CHẤM ĐIỂM BÀI LÀM TỰ LUẬN
        public async Task<IActionResult> Grade(int id)
        {
            // Đồng bộ ResultId làm khóa chính thay cho trường Id cũ
            var result = await _context.ExamResults
                .Include(r => r.Student)
                .Include(r => r.Exam)
                    .ThenInclude(e => e!.ExamDetails)
                .FirstOrDefaultAsync(r => r.ResultId == id);

            if (result == null) return NotFound();

            // Tìm toàn bộ các câu trả lời tự luận của lượt thi này
            var essayAnswers = await _context.EssayAnswers
                .Include(a => a.Question)
                .Where(a => a.ResultId == id)
                .ToListAsync();

            ViewBag.ExamResult = result;
            return View(essayAnswers);
        }

        // 3. XỬ LÝ LƯU ĐIỂM TỰ LUẬN ĐƯỢC GỬI LÊN TỪ FORM
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveScores(int resultId, Dictionary<int, double> essayScores)
        {
            var resultObj = await _context.ExamResults.FindAsync(resultId);
            if (resultObj == null) return NotFound();

            double totalEssayPoints = 0;

            if (essayScores != null)
            {
                foreach (var item in essayScores)
                {
                    int essayAnswerId = item.Key;
                    double score = item.Value;

                    if (score < 0) score = 0; // Chặn điểm âm bảo vệ toàn vẹn dữ liệu

                    var dbAnswer = await _context.EssayAnswers.FindAsync(essayAnswerId);
                    if (dbAnswer != null)
                    {
                        dbAnswer.EssayScore = score;
                        _context.EssayAnswers.Update(dbAnswer);
                    }
                    totalEssayPoints += score;
                }
            }

            // Tổng điểm cuối cùng = Điểm trắc nghiệm gốc + Tổng điểm tự luận mới chấm (Tối đa thang điểm 10)
            resultObj.Score = Math.Min(10, resultObj.ObjectiveScore + totalEssayPoints);

            _context.ExamResults.Update(resultObj);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }
    }
}