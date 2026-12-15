using datn.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using datn.Models;

namespace datn.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HomeController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);

            if (userIdClaim != null)
            {
                string cookieValue = userIdClaim.Value;
                int currentUserId = 0;
                var currentAccount = await _context.Accounts.FirstOrDefaultAsync(a =>
                    a.AccountId.ToString() == cookieValue || a.Username == cookieValue);

                if (currentAccount != null)
                {
                    currentUserId = currentAccount.AccountId;

                    // LUỒNG XỬ LÝ 1: NẾU TÀI KHOẢN LÀ SINH VIÊN (RoleId == 3)
                    if (currentAccount.RoleId == 3)
                    {
                        var studentClassIds = await _context.StudentClass
                            .Where(sc => sc.StudentId == currentUserId)
                            .Select(sc => sc.ClassId)
                            .ToListAsync();

                        if (studentClassIds == null || !studentClassIds.Any())
                        {
                            return View(new List<Exam>());
                        }

                        var availableExams = await _context.Exams
                            .Include(e => e.Subject)
                            .Where(e => e.ClassId.HasValue
                                     && studentClassIds.Contains(e.ClassId.Value)
                                     && e.IsPublished == true)
                            .ToListAsync();
                        var takenExamIds = await _context.ExamResults
                           .Where(er => er.AccountId == currentUserId)
                           .Select(er => er.ExamId)
                           .ToListAsync();
                        ViewBag.TakenExamIds = takenExamIds;
                        return View(availableExams);
                    }

                    // LUỒNG XỬ LÝ 2: NẾU LÀ GIÁO VIÊN (RoleId == 2)
                    else if (currentAccount.RoleId == 2)
                    {
                        var assignedClassIds = await _context.TeacherClass
                            .Where(tc => tc.TeacherId == currentUserId)
                            .Select(tc => tc.ClassId)
                            .Distinct() 
                            .ToListAsync();

                        if (assignedClassIds == null || !assignedClassIds.Any())
                        {
                            return View(new List<Exam>());
                        }
                        var teacherExams = await _context.Exams
                            .Include(e => e.Subject)
                            .Where(e => e.ClassId.HasValue && assignedClassIds.Contains(e.ClassId.Value))
                            .ToListAsync();

                        return View(teacherExams);
                    }

                    // LUỒNG XỬ LÝ 3: NẾU LÀ ADMIN (RoleId == 1)
                    else if (currentAccount.RoleId == 1)
                    {
                        var allExamsForAdmin = await _context.Exams
                            .Include(e => e.Subject)
                            .ToListAsync();
                        return View(allExamsForAdmin);
                    }
                }
            }
            return View(new List<Exam>());
        }

        public IActionResult Privacy()
        {
            return View();
        }
    }
}