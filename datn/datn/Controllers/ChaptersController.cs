using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using datn.Data;
using datn.Models;
using Microsoft.AspNetCore.Authorization;

namespace datn.Controllers
{
    [Authorize(Roles = "Admin,Teacher")] 
    public class ChaptersController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ChaptersController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. HIỂN THỊ DANH SÁCH 
        public async Task<IActionResult> Index(int? subjectId)
        {
            // Truyền danh sách môn học sang View để làm Dropdown chọn môn
            ViewData["SubjectList"] = new SelectList(_context.Subjects, "SubjectId", "SubjectName", subjectId);
            ViewData["SelectedSubjectId"] = subjectId; // Lưu lại ID môn đang chọn

            // Nếu người dùng chưa chọn môn nào -> Trả về danh sách rỗng để View hiện thông báo yêu cầu chọn
            if (subjectId == null)
            {
                return View(new List<Chapter>());
            }

            // Nếu đã chọn môn -> Chỉ lấy các chương của môn đó
            var chapters = await _context.Chapters
                .Include(c => c.Subject)
                .Where(c => c.SubjectId == subjectId)
                .OrderBy(c => c.ChapterName)
                .ToListAsync();

            return View(chapters);
        }

        // 2. FORM THÊM MỚI (GET) - Tự động điền sẵn môn học nếu đang xem môn đó
        public IActionResult Create(int? subjectId)
        {
            // Truyền danh sách Môn học sang View, tự động selected môn đang xem
            ViewData["SubjectId"] = new SelectList(_context.Subjects, "SubjectId", "SubjectName", subjectId);
            return View();
        }

        
        // 3. XỬ LÝ LƯU THÊM MỚI (POST) - ĐÃ BỔ SUNG CHỐNG TRÙNG CHƯƠNG TẬP TRUNG
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Chapter chapter)
        {
            ModelState.Remove("Subject");
            ModelState.Remove("Questions");

            // KIỂM TRA TRÙNG 
            if (chapter.SubjectId > 0 && !string.IsNullOrEmpty(chapter.ChapterName))
            {
                // Tìm xem trong Môn học này đã có chương nào trùng tên chưa
                bool isDuplicate = await _context.Chapters.AnyAsync(c =>
                    c.SubjectId == chapter.SubjectId &&
                    c.ChapterName.ToLower().Trim() == chapter.ChapterName.ToLower().Trim());

                if (isDuplicate)
                {
                    // Ép thêm một thông báo lỗi riêng cho trường ChapterName
                    ModelState.AddModelError("ChapterName", "Tên chương này đã tồn tại trong môn học hiện tại!");
                }
            }

            if (ModelState.IsValid)
            {
                _context.Add(chapter);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Đã thêm chương học mới thành công!";
                // Quay về trang index và giữ lại bộ lọc môn học vừa tạo cho tiện theo dõi
                return RedirectToAction(nameof(Index), new { subjectId = chapter.SubjectId });
            }

            // Nếu dính lỗi trùng, nạp lại dữ liệu cho Dropdown và trả lại giao diện để hiện thông báo lỗi đỏ
            ViewData["SubjectId"] = new SelectList(_context.Subjects, "SubjectId", "SubjectName", chapter.SubjectId);
            return View(chapter);
        }

        // 4. XỬ LÝ XÓA 
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var chapter = await _context.Chapters.FindAsync(id);
            if (chapter == null) return Json(new { success = false, message = "Không tìm thấy dữ liệu chương học này!" });

            // Ràng buộc: Nếu chương đang có câu hỏi thì không cho xóa
            bool hasQuestions = await _context.Questions.AnyAsync(q => q.ChapterId == id);
            if (hasQuestions)
                return Json(new { success = false, message = "Không thể xóa! Chương này đang chứa câu hỏi trong Ngân hàng." });

            _context.Chapters.Remove(chapter);
            await _context.SaveChangesAsync();
            return Json(new { success = true, message = "Đã xóa chương học thành công!" });
        }
        // 5. FORM CHỈNH SỬA (GET)
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var chapter = await _context.Chapters.FindAsync(id);
            if (chapter == null) return NotFound();

            // Nạp dữ liệu môn học vào SelectList, chọn sẵn môn hiện tại của chương
            ViewData["SubjectId"] = new SelectList(_context.Subjects, "SubjectId", "SubjectName", chapter.SubjectId);
            return View(chapter);
        }

        // 6. XỬ LÝ LƯU CHỈNH SỬA 
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Chapter chapter)
        {
            if (id != chapter.ChapterId) return NotFound();

            // Xóa validation rác của các thuộc tính liên kết
            ModelState.Remove("Subject");
            ModelState.Remove("Questions");

            // KIỂM TRA CHỐNG TRÙNG KHI CHỈNH SỬA
            if (chapter.SubjectId > 0 && !string.IsNullOrEmpty(chapter.ChapterName))
            {
                // Tìm xem trong môn học này có chương nào trùng tên NHƯNG phải KHÁC cái chương đang sửa không
                bool isDuplicate = await _context.Chapters.AnyAsync(c =>
                    c.SubjectId == chapter.SubjectId &&
                    c.ChapterId != chapter.ChapterId && 
                    c.ChapterName.ToLower().Trim() == chapter.ChapterName.ToLower().Trim());

                if (isDuplicate)
                {
                    // Bắn lỗi đỏ trực tiếp vào ô nhập tên chương trên giao diện
                    ModelState.AddModelError("ChapterName", "Tên chương này đã tồn tại trong môn học hiện tại!");
                }
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(chapter);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Đã cập nhật thông tin chương học thành công!";
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!ChapterExists(chapter.ChapterId)) return NotFound();
                    else throw;
                }

                // Lưu xong quay về đúng cái danh sách Môn học đang xem
                return RedirectToAction(nameof(Index), new { subjectId = chapter.SubjectId });
            }

            // Nếu dính lỗi, nạp lại dữ liệu cho Dropdown và trả lại giao diện để hiện chữ đỏ báo lỗi
            ViewData["SubjectId"] = new SelectList(_context.Subjects, "SubjectId", "SubjectName", chapter.SubjectId);
            return View(chapter);
        }

        // Hàm hỗ trợ kiểm tra tồn tại
        private bool ChapterExists(int id)
        {
            return _context.Chapters.Any(e => e.ChapterId == id);
        }
    }
}