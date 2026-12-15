using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using datn.Data;
using datn.Models;
using System.Linq;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;

namespace datn.Controllers
{
    
    [Authorize(Roles = "Student,Admin")]
    public class PracticeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public PracticeController(ApplicationDbContext context)
        {
            _context = context;
        }

        public IActionResult Index()
        {
            return View();
        }

        // LẤY ĐỀ TỪ KHO ĐỀ CŨ (Chỉ lấy đề năm trước)
        public async Task<IActionResult> PastExams()
        {
            int currentYear = DateTime.Now.Year;

            // Chỉ lấy những đề mà năm học không chứa năm hiện tại
            var pastExams = await _context.PastExams
                .Include(p => p.Subject)
                .Where(p => !p.AcademicYear.Contains(currentYear.ToString()))
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            // Lấy danh sách Môn học (để làm bộ lọc)
            ViewBag.Subjects = await _context.Subjects.ToListAsync();

            // Lấy danh sách Năm học duy nhất từ các đề cũ (để làm bộ lọc)
            ViewBag.AcademicYears = pastExams
                .Select(p => p.AcademicYear)
                .Distinct()
                .OrderByDescending(y => y)
                .ToList();

            return View(pastExams);
        }

        // Bắt đầu làm đề năm cũ
        public async Task<IActionResult> TakePastExam(int id)
        {
            var pastExam = await _context.PastExams
                .Include(p => p.Subject)
                .Include(p => p.PastExamQuestions).ThenInclude(pq => pq.Question).ThenInclude(q => q.QuestionOptions)
                .FirstOrDefaultAsync(p => p.PastExamId == id);

            if (pastExam == null) return NotFound();

            // Lấy TOÀN BỘ câu hỏi, sắp xếp Trắc nghiệm lên trước, Tự luận xuống cuối
            var questions = pastExam.PastExamQuestions
                .Select(pq => pq.Question)
                .OrderByDescending(q => q.QuestionType)
                .ToList();

            ViewBag.Questions = questions;
            return View("TakeMockExam", pastExam);
        }

        //CẤU HÌNH SINH ĐỀ LUYỆN TẬP TỰ ĐỘNG
        public async Task<IActionResult> CustomSetup()
        {
            ViewBag.Subjects = await _context.Subjects.ToListAsync();
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> StartCustom(int subjectId, List<int> chapterIds, string level, int qty)
        {
            // GIỚI HẠN AN TOÀN TỐI ĐA 50 CÂU
            if (qty <= 0) qty = 10;
            if (qty > 50) qty = 50;

            var query = _context.Questions
                .Include(q => q.QuestionOptions)
                .Where(q => q.SubjectId == subjectId && q.QuestionType == "Trắc nghiệm");

            // Lọc theo mảng các Chương đã chọn
            if (chapterIds != null && chapterIds.Any())
            {
                query = query.Where(q => q.ChapterId.HasValue && chapterIds.Contains(q.ChapterId.Value));
            }

            // Lọc theo Độ khó (Nếu có)
            if (!string.IsNullOrEmpty(level))
            {
                query = query.Where(q => q.Level == level);
            }

            // Bốc ngẫu nhiên (Guid.NewGuid) và lấy đúng số lượng (Take)
            var randomQuestions = await query
                .OrderBy(q => Guid.NewGuid())
                .Take(qty)
                .ToListAsync();

            var subject = await _context.Subjects.FindAsync(subjectId);
            ViewBag.ExamTitle = $"Luyện tập Trắc nghiệm: {subject?.SubjectName}";

            return View("TakePractice", randomQuestions);
        }

        
        // KHO BÀI TẬP TỰ LUẬN
        public async Task<IActionResult> EssayLibrary()
        {
            ViewBag.Subjects = await _context.Subjects.ToListAsync();
            return View();
        }

        // API lấy danh sách câu Tự luận
        [HttpGet]
        public async Task<IActionResult> GetEssays(int? subjectId, int? chapterId)
        {
            var query = _context.Questions.Include(q => q.Chapter).Where(q => q.QuestionType == "Tự luận");
            if (subjectId.HasValue) query = query.Where(q => q.SubjectId == subjectId);
            if (chapterId.HasValue) query = query.Where(q => q.ChapterId == chapterId);

            var essays = await query.Select(q => new {
                q.Content,
                q.Level,
                ChapterName = q.Chapter != null ? q.Chapter.ChapterName : "Chung"
            }).ToListAsync();

            return Json(essays);
        }

        
        // API Lấy Chương theo Môn học
        public IActionResult GetChapters(int subjectId) =>
            Json(_context.Chapters.Where(c => c.SubjectId == subjectId)
                 .Select(c => new {
                     c.ChapterId,
                     c.ChapterName,
                     c.Description 
                 }).ToList());
    }
}