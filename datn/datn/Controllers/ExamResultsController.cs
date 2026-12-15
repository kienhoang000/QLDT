using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using datn.Data;
using datn.Models;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace datn.Controllers
{
    [Authorize]
    public class ExamResultsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ExamResultsController(ApplicationDbContext context)
        {
            _context = context;
        }

        private List<T> ShuffleDeterministic<T>(List<T> list, int seed)
        {
            var rng = new Random(seed);
            var result = new List<T>(list);
            int n = result.Count;
            while (n > 1)
            {
                n--;
                int k = rng.Next(n + 1);
                T value = result[k];
                result[k] = result[n];
                result[n] = value;
            }
            return result;
        }

        public async Task<IActionResult> StudentHistory()
        {
            var currentUsername = User.Identity?.Name;
            var account = await _context.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Username == currentUsername);
            if (account == null) return Unauthorized();

            var results = await _context.ExamResults
                .AsNoTracking()
                .Include(er => er.Exam).ThenInclude(e => e!.Subject)
                .Where(er => er.AccountId == account.AccountId)
                .OrderByDescending(er => er.SubmitTime)
                .ToListAsync();

            return View(results);
        }

        public async Task<IActionResult> Details(int id)
        {
            var result = await _context.ExamResults
                .AsNoTracking()
                .Include(r => r.Exam).ThenInclude(e => e!.Subject)
                .Include(r => r.Exam).ThenInclude(e => e!.ExamDetails!)
                    .ThenInclude(ed => ed.Question).ThenInclude(q => q!.QuestionOptions)
                .FirstOrDefaultAsync(r => r.ResultId == id);

            if (result == null || result.Exam == null) return NotFound();

            var exam = result.Exam;
            int maxTotal = exam.MaxTotalQuestions > 0 ? exam.MaxTotalQuestions.Value : exam.ExamDetails.Count;
            int maxEssay = exam.MaxTotalQuestions > 0 ? exam.MaxEssayQuestions.Value : exam.ExamDetails.Count(e => e.Question?.QuestionType == "Tự luận");
            int maxObjective = maxTotal - maxEssay;

            int seed = result.AccountId * 1000 + result.ExamId;

            var allEssay = exam.ExamDetails.Where(ed => ed.Question?.QuestionType == "Tự luận").OrderBy(ed => ed.QuestionId).ToList();
            var allObjective = exam.ExamDetails.Where(ed => ed.Question?.QuestionType != "Tự luận").OrderBy(ed => ed.QuestionId).ToList();

            var essayQuestions = ShuffleDeterministic(allEssay, seed).Take(maxEssay).ToList();
            var objectiveQuestions = ShuffleDeterministic(allObjective, seed + 1).Take(maxObjective).ToList();

            var displayQuestions = ShuffleDeterministic(essayQuestions.Concat(objectiveQuestions).ToList(), seed + 2);

            int optSeed = seed + 3;
            foreach (var detail in displayQuestions)
            {
                if (detail.Question?.QuestionOptions != null && detail.Question.QuestionOptions.Any())
                {
                    var sortedOpts = detail.Question.QuestionOptions.OrderBy(o => o.OptionId).ToList();
                    detail.Question.QuestionOptions = ShuffleDeterministic(sortedOpts, optSeed++);
                }
            }

            var essayAnswers = await _context.EssayAnswers.AsNoTracking()
                .Where(ea => ea.ResultId == id)
                .ToDictionaryAsync(ea => ea.QuestionId);

            var studentAnswers = await _context.StudentAnswers.AsNoTracking()
                .Where(sa => sa.ResultId == id)
                .ToDictionaryAsync(sa => sa.QuestionId, sa => sa.OptionId);

            ViewBag.DisplayQuestions = displayQuestions; 
            ViewBag.EssayAnswers = essayAnswers;
            ViewBag.StudentAnswers = studentAnswers;

            return View(result);
        }

        [Authorize(Roles = "Admin,Teacher")]
        public async Task<IActionResult> TeacherReview(int id)
        {
            var result = await _context.ExamResults
                .AsNoTracking()
                .Include(r => r.Exam).ThenInclude(e => e!.Subject)
                .Include(r => r.Exam).ThenInclude(e => e!.ExamDetails!)
                    .ThenInclude(ed => ed.Question).ThenInclude(q => q!.QuestionOptions)
                .FirstOrDefaultAsync(r => r.ResultId == id);

            if (result == null || result.Exam == null) return NotFound();

            ViewBag.StudentAccount = await _context.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.AccountId == result.AccountId);

            var exam = result.Exam;
            int maxTotal = exam.MaxTotalQuestions > 0 ? exam.MaxTotalQuestions.Value : exam.ExamDetails.Count;
            int maxEssay = exam.MaxTotalQuestions > 0 ? exam.MaxEssayQuestions.Value : exam.ExamDetails.Count(e => e.Question?.QuestionType == "Tự luận");
            int maxObjective = maxTotal - maxEssay;

            int seed = result.AccountId * 1000 + result.ExamId;

            var allEssay = exam.ExamDetails.Where(ed => ed.Question?.QuestionType == "Tự luận").OrderBy(ed => ed.QuestionId).ToList();
            var allObjective = exam.ExamDetails.Where(ed => ed.Question?.QuestionType != "Tự luận").OrderBy(ed => ed.QuestionId).ToList();

            var essayQuestions = ShuffleDeterministic(allEssay, seed).Take(maxEssay).ToList();
            var objectiveQuestions = ShuffleDeterministic(allObjective, seed + 1).Take(maxObjective).ToList();

            var filteredDetails = ShuffleDeterministic(essayQuestions.Concat(objectiveQuestions).ToList(), seed + 2);

            int optSeed = seed + 3;
            foreach (var detail in filteredDetails)
            {
                if (detail.Question?.QuestionOptions != null && detail.Question.QuestionOptions.Any())
                {
                    var sortedOpts = detail.Question.QuestionOptions.OrderBy(o => o.OptionId).ToList();
                    detail.Question.QuestionOptions = ShuffleDeterministic(sortedOpts, optSeed++);
                }
            }

            ViewBag.DisplayQuestions = filteredDetails;

            ViewBag.EssayAnswers = await _context.EssayAnswers.AsNoTracking().Where(ea => ea.ResultId == id).ToDictionaryAsync(ea => ea.QuestionId);
            ViewBag.StudentAnswers = await _context.StudentAnswers.AsNoTracking().Where(sa => sa.ResultId == id).ToDictionaryAsync(sa => sa.QuestionId, sa => sa.OptionId);

            return View(result);
        }
    }
}