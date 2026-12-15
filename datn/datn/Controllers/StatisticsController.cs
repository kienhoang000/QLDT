using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using datn.Data;
using datn.Models;
using ClosedXML.Excel;
using System.Linq;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.IO;

namespace datn.Controllers
{
    [Authorize(Roles = "Admin,Teacher")]
    public class StatisticsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public StatisticsController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.Subjects = await _context.Subjects.ToListAsync();
            return View();
        }

        public IActionResult GetClasses(int subjectId) =>
            Json(_context.TeacherClass.Where(tc => tc.SubjectId == subjectId)
                 .Select(tc => new { tc.ClassId, tc.Class.ClassName }).Distinct().ToList());

        public IActionResult GetExams(int classId) =>
            Json(_context.Exams.Where(e => e.ClassId == classId)
                 .Select(e => new { e.ExamId, e.ExamName }).ToList());

        [HttpGet]
        public async Task<IActionResult> GetStatisticsData(int classId, int examId)
        {
            try
            {
                // 1. Lấy dữ liệu trên RAM (ĐÃ BỔ SUNG GỌI ResultId VÀ TabSwitchCount LÊN)
                var rawResults = await _context.ExamResults
                    .Where(r => r.ExamId == examId)
                    .Select(r => new { r.ResultId, r.AccountId, r.Score, r.TabSwitchCount })
                    .ToListAsync();

                // Lọc bỏ bài thi đúp (Lấy object có điểm cao nhất thay vì chỉ lấy mỗi con số điểm)
                var takenResults = rawResults
                    .GroupBy(r => r.AccountId)
                    .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Score).First());

                // 2. Kéo danh sách lớp
                var classRoster = await _context.StudentClass
                    .Include(sc => sc.Student)
                    .Where(sc => sc.ClassId == classId)
                    .ToListAsync();

                var enrolledAccountIds = classRoster.Select(sc => sc.StudentId).ToList();
                var outsideTakersIds = takenResults.Keys.Except(enrolledAccountIds).ToList();

                var outsideStudents = new List<Account>();
                if (outsideTakersIds.Any())
                {
                    outsideStudents = await _context.Accounts
                        .Where(a => outsideTakersIds.Contains(a.AccountId))
                        .ToListAsync();
                }

                int totalEnrolled = classRoster.Count;
                int takenCount = takenResults.Count;
                int missingCount = classRoster.Count(sc => !takenResults.ContainsKey(sc.StudentId));

                // 4. Lập bảng điểm chi tiết (TRUYỀN THÊM DỮ LIỆU GIAN LẬN XUỐNG VIEW)
                var detailedList = classRoster.Where(sc => sc.Student != null).Select(sc => new {
                    StudentId = sc.StudentId,
                    Username = sc.Student.Username,
                    FullName = sc.Student.FullName,
                    HasTaken = takenResults.ContainsKey(sc.StudentId),
                    Score = takenResults.ContainsKey(sc.StudentId) ? takenResults[sc.StudentId].Score : 0.0,
                    TabSwitchCount = takenResults.ContainsKey(sc.StudentId) ? takenResults[sc.StudentId].TabSwitchCount : 0,
                    ResultId = takenResults.ContainsKey(sc.StudentId) ? takenResults[sc.StudentId].ResultId : 0
                }).ToList();

                // Nhét thêm "Khách" vào bảng
                detailedList.AddRange(outsideStudents.Select(s => new {
                    StudentId = s.AccountId,
                    Username = s.Username + " (Test)",
                    FullName = s.FullName,
                    HasTaken = true,
                    Score = takenResults[s.AccountId].Score,
                    TabSwitchCount = takenResults[s.AccountId].TabSwitchCount,
                    ResultId = takenResults[s.AccountId].ResultId
                }));

                detailedList = detailedList.OrderBy(x => x.FullName).ToList();

                // 5. Tính toán phân bổ biểu đồ tròn
                var allScoresForChart = detailedList.Select(x => x.Score).ToList();
                var counts = new[] {
                    allScoresForChart.Count(s => s < 5),
                    allScoresForChart.Count(s => s >= 5 && s < 6.5),
                    allScoresForChart.Count(s => s >= 6.5 && s < 8),
                    allScoresForChart.Count(s => s >= 8)
                };

                double average = allScoresForChart.Any() ? Math.Round(allScoresForChart.Average(), 2) : 0;

                return Json(new
                {
                    total = totalEnrolled,
                    taken = takenCount,
                    missing = missingCount,
                    average = average,
                    counts = counts,
                    students = detailedList
                });
            }
            catch (Exception ex)
            {
                return BadRequest(new { message = "Lỗi xử lý hệ thống: " + ex.Message });
            }
        }

        //xuất file điểm 
        [HttpGet]
        public async Task<IActionResult> ExportExcel(int classId, int examId)
        {
            var exam = await _context.Exams.FindAsync(examId);
            var cls = await _context.Class.FindAsync(classId);
            if (exam == null || cls == null) return NotFound();

            var rawResults = await _context.ExamResults.Where(r => r.ExamId == examId).Select(r => new { r.AccountId, r.Score }).ToListAsync();
            var takenResults = rawResults.GroupBy(r => r.AccountId).ToDictionary(g => g.Key, g => g.Max(r => r.Score));

            var classRoster = await _context.StudentClass.Include(sc => sc.Student).Where(sc => sc.ClassId == classId).ToListAsync();

            using (var workbook = new XLWorkbook())
            {
                var worksheet = workbook.Worksheets.Add("Bảng Điểm");

                worksheet.Cell(1, 1).Value = $"BẢNG ĐIỂM BÀI THI: {exam.ExamName.ToUpper()}";
                worksheet.Range("A1:E1").Merge().Style.Font.SetBold().Font.FontSize = 14;
                worksheet.Cell(2, 1).Value = $"Lớp: {cls.ClassName} | Sĩ số: {classRoster.Count}";

                worksheet.Cell(4, 1).Value = "STT";
                worksheet.Cell(4, 2).Value = "Mã SV";
                worksheet.Cell(4, 3).Value = "Họ và Tên";
                worksheet.Cell(4, 4).Value = "Trạng thái";
                worksheet.Cell(4, 5).Value = "Điểm";
                worksheet.Range("A4:E4").Style.Font.SetBold().Fill.BackgroundColor = XLColor.LightGray;

                int row = 5;
                int stt = 1;
                foreach (var sc in classRoster.OrderBy(x => x.Student.FullName))
                {
                    bool hasTaken = takenResults.ContainsKey(sc.StudentId);
                    double score = hasTaken ? takenResults[sc.StudentId] : 0;

                    worksheet.Cell(row, 1).Value = stt++;
                    worksheet.Cell(row, 2).Value = sc.Student.Username;
                    worksheet.Cell(row, 3).Value = sc.Student.FullName;
                    worksheet.Cell(row, 4).Value = hasTaken ? "Đã nộp bài" : "Bỏ thi";
                    worksheet.Cell(row, 5).Value = score;

                    if (!hasTaken || score < 5) worksheet.Cell(row, 5).Style.Font.FontColor = XLColor.Red;
                    row++;
                }
                worksheet.Columns().AdjustToContents();

                using (var stream = new MemoryStream())
                {
                    workbook.SaveAs(stream);
                    var content = stream.ToArray();
                    return File(content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", $"BangDiem_{cls.ClassName}.xlsx");
                }
            }
        }
    }
}