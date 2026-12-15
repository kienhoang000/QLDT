using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using datn.Data;
using datn.Models;
using System.Security.Cryptography;
using System.Text;
using System.Net.Mail;
using System.Net;

namespace datn.Controllers
{
    public class AuthController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IConfiguration _config; 

        public AuthController(ApplicationDbContext context, IConfiguration config)
        {
            _context = context;
            _config = config;
        }

        // --- HÀM MÃ HÓA SHA-256 ---
        private string HashPassword(string password)
        {
            using (SHA256 sha256Hash = SHA256.Create())
            {
                byte[] bytes = sha256Hash.ComputeHash(Encoding.UTF8.GetBytes(password));
                StringBuilder builder = new StringBuilder();
                for (int i = 0; i < bytes.Length; i++) builder.Append(bytes[i].ToString("x2"));
                return builder.ToString();
            }
        }

        [HttpGet]
        public IActionResult Login()
        {
            if (User.Identity != null && User.Identity.IsAuthenticated) return RedirectToAction("Index", "Home");
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(string username, string password)
        {
            var account = await _context.Accounts.Include(a => a.Role).FirstOrDefaultAsync(a => a.Username == username);

            if (account == null || !account.IsActive)
            {
                ViewBag.Error = "Tài khoản không tồn tại hoặc đã bị khóa!";
                return View();
            }

            string hashedPassword = HashPassword(password);
            if (account.PasswordHash != hashedPassword && account.PasswordHash != password)
            {
                ViewBag.Error = "Tên đăng nhập hoặc mật khẩu không chính xác!";
                return View();
            }

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, account.Username),
                new Claim(ClaimTypes.GivenName, account.FullName),
                new Claim(ClaimTypes.Role, account.Role?.RoleName ?? "Student"),
                new Claim(ClaimTypes.NameIdentifier, account.AccountId.ToString())
            };

            var claimsIdentity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(claimsIdentity));

            return RedirectToAction("Index", "Home");
        }

        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login");
        }

        

        [HttpPost]
        public async Task<IActionResult> SendOTP([FromBody] ForgotPasswordRequest request)
        {
            var account = await _context.Accounts.FirstOrDefaultAsync(a => a.Email == request.Email);
            if (account == null) return Json(new { success = false, message = "Email này chưa được đăng ký trong hệ thống!" });

            // Tạo OTP 6 số ngẫu nhiên
            string otp = new Random().Next(100000, 999999).ToString();
            account.ResetToken = otp;
            account.ResetTokenExpiry = DateTime.Now.AddMinutes(5); // Mã sống 5 phút
            await _context.SaveChangesAsync();

            // Gửi email
            try
            {
                var smtp = _config.GetSection("SmtpSettings");
                using (var client = new SmtpClient(smtp["Server"], int.Parse(smtp["Port"])))
                {
                    client.Credentials = new NetworkCredential(smtp["SenderEmail"], smtp["Password"]);
                    client.EnableSsl = true;

                    var mailMessage = new MailMessage
                    {
                        From = new MailAddress(smtp["SenderEmail"], smtp["SenderName"]),
                        Subject = "Mã xác thực khôi phục mật khẩu - STU Portal",
                        Body = $"<h3>Chào {account.FullName},</h3><p>Mã xác thực (OTP) của bạn là: <strong style='font-size: 24px; color: #0d6efd;'>{otp}</strong></p><p>Mã này sẽ hết hạn trong vòng 5 phút. Vui lòng không chia sẻ mã này cho bất kỳ ai.</p>",
                        IsBodyHtml = true,
                    };
                    mailMessage.To.Add(account.Email);
                    await client.SendMailAsync(mailMessage);
                }
                return Json(new { success = true, message = "Mã OTP đã được gửi đến email của bạn!" });
            }
            catch (Exception)
            {
                return Json(new { success = false, message = "Lỗi gửi mail! Vui lòng cấu hình SMTP chuẩn xác." });
            }
        }

        [HttpPost]
        public async Task<IActionResult> VerifyOTP([FromBody] VerifyOTPRequest request)
        {
            var account = await _context.Accounts.FirstOrDefaultAsync(a => a.Email == request.Email && a.ResetToken == request.Otp);

            if (account == null) return Json(new { success = false, message = "Mã OTP không chính xác!" });
            if (account.ResetTokenExpiry < DateTime.Now) return Json(new { success = false, message = "Mã OTP đã hết hạn! Vui lòng gửi lại." });

            return Json(new { success = true });
        }

        [HttpPost]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
        {
            var account = await _context.Accounts.FirstOrDefaultAsync(a => a.Email == request.Email && a.ResetToken == request.Otp);
            if (account == null || account.ResetTokenExpiry < DateTime.Now) return Json(new { success = false, message = "Phiên thay đổi mật khẩu không hợp lệ!" });

            // Đổi mật khẩu & xóa OTP
            account.PasswordHash = HashPassword(request.NewPassword);
            account.ResetToken = null;
            account.ResetTokenExpiry = null;
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Đổi mật khẩu thành công! Bạn có thể đăng nhập ngay." });
        }
    }

    // Các class hứng dữ liệu từ AJAX
    public class ForgotPasswordRequest { public string Email { get; set; } }
    public class VerifyOTPRequest { public string Email { get; set; } public string Otp { get; set; } }
    public class ResetPasswordRequest { public string Email { get; set; } public string Otp { get; set; } public string NewPassword { get; set; } }
}