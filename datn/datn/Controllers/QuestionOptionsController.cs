using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using datn.Data;
using datn.Models;

namespace datn.Controllers
{
    public class QuestionOptionsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public QuestionOptionsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. XEM DANH SÁCH ĐÁP ÁN CỦA MỘT CÂU HỎI CỤ THỂ
        public async Task<IActionResult> Index(int? questionId)
        {
            if (questionId == null) return NotFound();

            // Lấy ra câu hỏi hiện tại
            var question = await _context.Questions
                .Include(q => q.Subject)
                .FirstOrDefaultAsync(q => q.QuestionId == questionId);

            if (question == null) return NotFound();

            // Lấy danh sách các đáp án của câu hỏi đó
            var options = await _context.QuestionOptions
                .Where(o => o.QuestionId == questionId)
                .ToListAsync();

            ViewBag.Question = question;
            return View(options);
        }

        // 2. TRANG THÊM MỚI ĐÁP ÁN 
        public IActionResult Create(int questionId)
        {
            ViewBag.QuestionId = questionId;
            return View();
        }

        // 3. XỬ LÝ LƯU ĐÁP ÁN MỚI
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("OptionId,OptionText,IsCorrect,QuestionId")] QuestionOption questionOption)
        {
            if (ModelState.IsValid)
            {
                _context.Add(questionOption);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index), new { questionId = questionOption.QuestionId });
            }
            return View(questionOption);
        }
    }
}