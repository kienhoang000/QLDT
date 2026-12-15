using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using datn.Data;
using datn.Models;
using System.Security.Cryptography;
using System.Text;

namespace datn.Controllers
{
    [Authorize]
    public class ProfileController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ProfileController(ApplicationDbContext context)
        {
            _context = context;
        }

        private string HashPassword(string password)
        {
            using (SHA256 sha256Hash = SHA256.Create())
            {
                byte[] bytes = sha256Hash.ComputeHash(Encoding.UTF8.GetBytes(password));
                StringBuilder builder = new StringBuilder();
                for (int i = 0; i < bytes.Length; i++)
                {
                    builder.Append(bytes[i].ToString("x2"));
                }
                return builder.ToString();
            }
        }

        public async Task<IActionResult> Index()
        {
            var currentUsername = User.Identity?.Name;
            var account = await _context.Accounts.FirstOrDefaultAsync(a => a.Username == currentUsername);

            if (account == null) return Unauthorized();

            ViewBag.AccountInfo = account;
            return View(new ChangePasswordViewModel());
        }
        //Đổi password
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            var currentUsername = User.Identity?.Name;
            var account = await _context.Accounts.FirstOrDefaultAsync(a => a.Username == currentUsername);

            if (account == null) return Unauthorized();
            ViewBag.AccountInfo = account;

            if (!ModelState.IsValid)
            {
                return View("Index", model);
            }

            string hashedCurrentPassword = HashPassword(model.CurrentPassword);

            // KIỂM TRA MẬT KHẨU CŨ (So sánh bản đã mã hóa, hoặc cho phép bản chưa mã hóa với user cũ)
            if (account.PasswordHash != hashedCurrentPassword && account.PasswordHash != model.CurrentPassword)
            {
                ModelState.AddModelError("CurrentPassword", "Mật khẩu hiện tại không chính xác.");
                return View("Index", model);
            }

            //  BẮT ĐẦU LƯU MẬT KHẨU MỚI DƯỚI DẠNG MÃ HÓA SHA-256
            account.PasswordHash = HashPassword(model.NewPassword);

            _context.Accounts.Update(account);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Đổi mật khẩu thành công và đã được mã hóa an toàn!";
            return RedirectToAction(nameof(Index));
        }
    }
}