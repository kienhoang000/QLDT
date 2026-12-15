using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using datn.Models;
using datn.Data;

namespace datn.Controllers
{
    public class SubjectsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public SubjectsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. TRANG DANH SÁCH MÔN HỌC
        public async Task<IActionResult> Index()
        {
            var subjects = await _context.Subjects.ToListAsync();
            return View(subjects);
        }

        // 2. TRANG THÊM MỚI 
        public IActionResult Create()
        {
            return View();
        }

        // 3. XỬ LÝ THÊM MỚI 
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("SubjectId,SubjectName,Description")] Subject subject)
        {
            if (ModelState.IsValid)
            {
                //  KIỂM TRA TRÙNG TÊN MÔN HỌC KHI TẠO MỚI
                string normalizedName = subject.SubjectName.Trim().ToLower();
                bool isDuplicate = await _context.Subjects
                    .AnyAsync(s => s.SubjectName.ToLower().Trim() == normalizedName);

                if (isDuplicate)
                {
                    // Đẩy lỗi về View để báo cho người dùng
                    ModelState.AddModelError("SubjectName", "Tên môn học này đã tồn tại trong hệ thống!");
                    return View(subject);
                }

                _context.Add(subject);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã thêm môn học thành công!";
                return RedirectToAction(nameof(Index));
            }
            return View(subject);
        }

        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var subject = await _context.Subjects.FindAsync(id);
            if (subject == null) return NotFound();

            return View(subject);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("SubjectId,SubjectName,Description")] Subject subject)
        {
            if (id != subject.SubjectId) return NotFound();

            if (ModelState.IsValid)
            {
                //KIỂM TRA TRÙNG TÊN KHI SỬA (PHẢI LOẠI TRỪ CHÍNH NÓ)
                string normalizedName = subject.SubjectName.Trim().ToLower();

                // Kiểm tra xem có môn nào khác (khác ID) mà trùng tên không
                bool isDuplicate = await _context.Subjects
                    .AnyAsync(s => s.SubjectName.ToLower().Trim() == normalizedName && s.SubjectId != id);

                if (isDuplicate)
                {
                    // Đẩy lỗi về View
                    ModelState.AddModelError("SubjectName", "Tên môn học này đã bị trùng với một môn khác!");
                    return View(subject);
                }

                try
                {
                    _context.Update(subject);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Đã cập nhật môn học thành công!";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!SubjectExists(subject.SubjectId)) return NotFound();
                    else throw;
                }
                return RedirectToAction(nameof(Index));
            }
            return View(subject);
        }

        private bool SubjectExists(int id) { return _context.Subjects.Any(e => e.SubjectId == id); }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var subject = await _context.Subjects.FindAsync(id);
            if (subject == null)
            {
                return Json(new { success = false, message = "Không tìm thấy môn học!" });
            }

            // Không cho xóa nếu môn học đã có câu hỏi trong ngân hàng
            bool hasQuestions = await _context.Questions.AnyAsync(q => q.SubjectId == id);
            if (hasQuestions)
            {
                return Json(new { success = false, message = "Không thể xóa! Môn học này đang chứa câu hỏi trong Ngân hàng." });
            }

            try
            {
                _context.Subjects.Remove(subject);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Đã xóa môn học thành công!" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Lỗi khi xóa: " + ex.Message });
            }
        }
    }
}