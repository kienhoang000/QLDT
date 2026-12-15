using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using datn.Data;
//Lịch sử thi của sinh viên, xem chi tiết bài làm và điểm số tự luận đã được giáo viên chấm
namespace datn.Controllers
{
    [Authorize(Roles = "Student")] 
    public class StudentResultsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public StudentResultsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. TRANG DANH SÁCH LỊCH SỬ THI KHÁI QUÁT
        public async Task<IActionResult> Index()
        {
            var currentUsername = User.Identity?.Name;
            var account = await _context.Accounts.FirstOrDefaultAsync(a => a.Username == currentUsername);
            if (account == null) return Unauthorized();

            // Lấy toàn bộ danh sách kết quả thi của sinh viên này
            var history = await _context.ExamResults
                .Include(r => r.Exam)
                    .ThenInclude(e => e!.Subject)
                .Where(r => r.AccountId == account.AccountId)
                .OrderByDescending(r => r.SubmitTime)
                .ToListAsync();

            return View(history);
        }

        // 2. TRANG XEM CHI TIẾT ĐÁP ÁN VÀ BÀI LÀM TỰ LUẬN
        public async Task<IActionResult> Details(int id)
        {
            var result = await _context.ExamResults
                .Include(r => r.Exam)
                    .ThenInclude(e => e!.Subject)
                .Include(r => r.Exam!.ExamDetails!)
                    .ThenInclude(ed => ed.Question)
                        .ThenInclude(q => q!.QuestionOptions)
                .FirstOrDefaultAsync(r => r.ResultId == id);

            if (result == null) return NotFound();

            // Lấy chi tiết các câu tự luận sinh viên gõ kèm điểm giáo viên đã chấm
            var essayAnswers = await _context.EssayAnswers
                .Where(ea => ea.ResultId == id)
                .ToDictionaryAsync(ea => ea.QuestionId);

            ViewBag.EssayAnswers = essayAnswers;
            return View(result);
        }
    }
}