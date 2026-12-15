using ClosedXML.Excel;
using datn.Data;
using datn.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Text;
using System.Security.Cryptography; 
using System.Text;

namespace datn.Controllers
{
    public class AccountsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AccountsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. TRANG DANH SÁCH TÀI KHOẢN
        public async Task<IActionResult> Index()
        {
            var accounts = await _context.Accounts.Include(a => a.Role).ToListAsync();
            return View(accounts);
        }

        // 2. TRANG TẠO MỚI TÀI KHOẢN (GIAO DIỆN)
        public IActionResult Create()
        {
            ViewData["RoleId"] = new SelectList(_context.Roles, "RoleId", "RoleName");
            return View();
        }

        // 3. XỬ LÝ LƯU TÀI KHOẢN MỚI VÀO DATABASE
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("AccountId,Username,PasswordHash,FullName,Email,RoleId")] Account account)
        {
            // BÁO LỖI NẾU TẠO THỦ CÔNG BỊ TRÙNG USERNAME
            if (_context.Accounts.Any(a => a.Username == account.Username))
            {
                ModelState.AddModelError("Username", "Tên đăng nhập này đã tồn tại trong hệ thống. Vui lòng chọn tên khác!");
            }

            if (ModelState.IsValid)
            {
                account.PasswordHash = HashPassword(account.PasswordHash);
                account.IsActive = true; // Mặc định kích hoạt tài khoản mới
                _context.Add(account);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Tạo tài khoản mới thành công!";
                return RedirectToAction(nameof(Index));
            }
            ViewData["RoleId"] = new SelectList(_context.Roles, "RoleId", "RoleName", account.RoleId);
            return View(account);
        }

        //ĐỔI TRẠNG THÁI (KHÓA / MỞ KHÓA) TÀI KHOẢN
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStatus(int id)
        {
            var account = await _context.Accounts.FindAsync(id);
            if (account == null)
                return Json(new { success = false, message = "Không tìm thấy tài khoản!" });

            string currentUsername = User.Identity.Name;
            if (account.Username == currentUsername)
                return Json(new { success = false, message = "Bạn không thể tự vô hiệu hóa tài khoản của chính mình!" });

            account.IsActive = !account.IsActive;
            _context.Update(account);
            await _context.SaveChangesAsync();

            string statusText = account.IsActive ? "Kích hoạt" : "Vô hiệu hóa";
            return Json(new { success = true, message = $"Đã {statusText} tài khoản thành công!", isActive = account.IsActive });
        }

        // XÓA TÀI KHOẢN VĨNH VIỄN
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var account = await _context.Accounts.FindAsync(id);
            if (account == null)
                return Json(new { success = false, message = "Không tìm thấy tài khoản!" });

            if (account.IsActive)
                return Json(new { success = false, message = "Tài khoản đang hoạt động. Vui lòng Vô hiệu hóa trước khi xóa!" });

            try
            {
                _context.Accounts.Remove(account);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Đã xóa tài khoản vĩnh viễn!" });
            }
            catch (Exception)
            {
                return Json(new { success = false, message = "Không thể xóa do tài khoản này đang dính dữ liệu (Lớp học, Bài thi...)." });
            }
        }

        //GET: Hiển thị form chỉnh sửa
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var account = await _context.Accounts.FindAsync(id);
            if (account == null) return NotFound();

            ViewBag.Roles = new SelectList(_context.Roles, "RoleId", "RoleName", account.RoleId);
            return View(account);
        }

        // POST: Xử lý lưu dữ liệu chỉnh sửa
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, string FullName, string Email, int RoleId)
        {
            var existingAccount = await _context.Accounts.FindAsync(id);
            if (existingAccount == null) return NotFound();

            if (existingAccount.Username == User.Identity.Name && existingAccount.RoleId != RoleId)
            {
                TempData["Error"] = "Lỗi bảo mật: Bạn không thể tự thay đổi Vai trò của chính mình!";
                return RedirectToAction(nameof(Index));
            }

            if (string.IsNullOrWhiteSpace(FullName))
            {
                ModelState.AddModelError("FullName", "Họ tên không được để trống");
            }

            if (ModelState.IsValid)
            {
                existingAccount.FullName = FullName;
                existingAccount.Email = Email;
                existingAccount.RoleId = RoleId;

                try
                {
                    _context.Update(existingAccount);
                    await _context.SaveChangesAsync();
                    TempData["Success"] = "Cập nhật thông tin tài khoản thành công!";
                    return RedirectToAction(nameof(Index));
                }
                catch (Exception ex)
                {
                    ModelState.AddModelError("", "Lỗi hệ thống khi lưu: " + ex.Message);
                }
            }

            ViewBag.Roles = new SelectList(_context.Roles, "RoleId", "RoleName", RoleId);
            return View(existingAccount);
        }

        // --- POST: XỬ LÝ HÀNG LOẠT BẰNG EXCEL (IMPORT / KHÓA / MỞ KHÓA / XÓA) ---
        [HttpPost]
        [Route("Accounts/ProcessExcelBulk")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ProcessExcelBulk(IFormFile uploadFile, string actionType)
        {
            if (uploadFile == null || !uploadFile.FileName.EndsWith(".xlsx"))
            {
                TempData["Error"] = "Vui lòng chọn file Excel (.xlsx) hợp lệ!";
                return RedirectToAction(nameof(Index));
            }

            int successCount = 0;
            int errorCount = 0;
            string currentUser = User.Identity?.Name ?? "";

            // Bộ nhớ tạm chống trùng ngay trong file Excel
            var importedUsernames = new HashSet<string>();

            using (var stream = new MemoryStream())
            {
                await uploadFile.CopyToAsync(stream);
                using (var workbook = new XLWorkbook(stream))
                {
                    var worksheet = workbook.Worksheet(1);
                    var rows = worksheet.RangeUsed().RowsUsed().Skip(1); // Bỏ qua dòng tiêu đề

                    foreach (var row in rows)
                    {
                        // Cột B (Cột 2) luôn chứa Tên đăng nhập
                        string username = row.Cell(2).Value.ToString().Trim();
                        if (string.IsNullOrEmpty(username)) continue;

                        switch (actionType)
                        {
                            case "import":
                                string fullName = row.Cell(3).Value.ToString().Trim();
                                string email = row.Cell(4).Value.ToString().Trim();
                                string rawPassword = row.Cell(5).Value.ToString().Trim();
                                string roleStr = row.Cell(6).Value.ToString().Trim();

                                if (string.IsNullOrEmpty(fullName) || _context.Accounts.Any(a => a.Username == username) || importedUsernames.Contains(username))
                                {
                                    errorCount++; continue;
                                }

                                importedUsernames.Add(username);
                                if (string.IsNullOrEmpty(rawPassword)) rawPassword = "Aa@123456";

                                _context.Accounts.Add(new Account
                                {
                                    Username = username,
                                    FullName = fullName,
                                    Email = email,
                                    PasswordHash = HashPassword(rawPassword), 
                                    RoleId = roleStr.ToLower() == "teacher" ? 2 : 3,
                                    IsActive = true
                                });
                                successCount++;
                                break;

                            case "deactivate":
                                var accToDeactivate = await _context.Accounts.FirstOrDefaultAsync(a => a.Username == username);
                                if (accToDeactivate != null && accToDeactivate.Username != currentUser && accToDeactivate.IsActive)
                                {
                                    accToDeactivate.IsActive = false;
                                    _context.Update(accToDeactivate);
                                    successCount++;
                                }
                                else { errorCount++; }
                                break;

                            // MỞ KHÓA TÀI KHOẢN
                            case "activate":
                                var accToActivate = await _context.Accounts.FirstOrDefaultAsync(a => a.Username == username);
                                // Chỉ mở khóa nếu tài khoản tồn tại và hiện ĐANG BỊ KHÓA (IsActive == false)
                                if (accToActivate != null && !accToActivate.IsActive)
                                {
                                    accToActivate.IsActive = true;
                                    _context.Update(accToActivate);
                                    successCount++;
                                }
                                else { errorCount++; }
                                break;

                            case "delete":
                                var accToDelete = await _context.Accounts.FirstOrDefaultAsync(a => a.Username == username);
                                if (accToDelete != null && accToDelete.Username != currentUser)
                                {
                                    try
                                    {
                                        _context.Accounts.Remove(accToDelete);
                                        await _context.SaveChangesAsync();
                                        successCount++;
                                    }
                                    catch (Exception)
                                    {
                                        _context.Entry(accToDelete).State = EntityState.Unchanged;
                                        errorCount++;
                                    }
                                }
                                else { errorCount++; }
                                break;
                        }
                    }
                }
            }

            if (actionType != "delete")
            {
                await _context.SaveChangesAsync();
            }

            // 🌟 CẬP NHẬT LẠI TÊN HÀNH ĐỘNG CHO THÔNG BÁO 
            string actionName = "";
            if (actionType == "import") actionName = "Tạo mới";
            else if (actionType == "deactivate") actionName = "Vô hiệu hóa";
            else if (actionType == "activate") actionName = "Mở khóa";
            else actionName = "Xóa";

            TempData["Success"] = $"Đã {actionName} thành công {successCount} tài khoản. Bỏ qua {errorCount} tài khoản (lỗi/trùng/ràng buộc).";

            return RedirectToAction(nameof(Index));
        }

        // HÀM MÃ HÓA MẬT KHẨU
        private string HashPassword(string password)
        {
            if (string.IsNullOrEmpty(password)) return password; // An toàn: Tránh lỗi khi pass rỗng

            using (SHA256 sha256Hash = SHA256.Create())
            {
                byte[] bytes = sha256Hash.ComputeHash(Encoding.UTF8.GetBytes(password));
                StringBuilder builder = new StringBuilder();
                for (int i = 0; i < bytes.Length; i++) builder.Append(bytes[i].ToString("x2"));
                return builder.ToString();
            }
        }

        // --- GET: TẢI FILE EXCEL MẪU ---
        [HttpGet]
        public IActionResult DownloadTemplate()
        {
            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Template");

                // 1. Tạo tiêu đề các cột
                worksheet.Cell(1, 1).Value = "STT";
                worksheet.Cell(1, 2).Value = "Tên đăng nhập (*)";
                worksheet.Cell(1, 3).Value = "Họ và tên (*)";
                worksheet.Cell(1, 4).Value = "Email";
                worksheet.Cell(1, 5).Value = "Mật khẩu (Trống = mặc định)";
                worksheet.Cell(1, 6).Value = "Vai trò (Teacher/Student)";

                // 2. Trang trí Header cho đẹp
                var headerRow = worksheet.Row(1);
                headerRow.Style.Font.Bold = true;
                headerRow.Style.Fill.BackgroundColor = XLColor.LightCyan;
                headerRow.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;

                // 3. Thêm 1 dòng dữ liệu mẫu
                worksheet.Cell(2, 1).Value = 1;
                worksheet.Cell(2, 2).Value = "sinhvien01";
                worksheet.Cell(2, 3).Value = "Nguyễn Văn A";
                worksheet.Cell(2, 4).Value = "nva@stu.edu.vn";
                worksheet.Cell(2, 5).Value = "";
                worksheet.Cell(2, 6).Value = "Student";

                // Tự động căn chỉnh độ rộng cột
                worksheet.Columns().AdjustToContents();

                // 4. Xuất file
                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    var content = stream.ToArray();
                    return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Account_Template.xlsx");
                }
            }
        }
    }
}