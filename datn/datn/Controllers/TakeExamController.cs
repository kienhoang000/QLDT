using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Caching.Memory;
using datn.Data;
using datn.Models;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Threading;

namespace datn.Controllers
{
    [Authorize(Roles = "Student,Admin")]
    public class TakeExamController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IMemoryCache _cache;
        private static readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1);

        public TakeExamController(ApplicationDbContext context, IMemoryCache cache)
        {
            _context = context;
            _cache = cache;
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

        [Authorize(Roles = "Student")]
        public async Task<IActionResult> Index(int id)
        {
            var currentUsername = User.Identity?.Name;
            var account = await _context.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Username == currentUsername);
            if (account == null) return Unauthorized();

            var exam = await _context.Exams
                .AsNoTracking()
                .Include(e => e.Subject)
                .Include(e => e.ExamDetails!)
                    .ThenInclude(ed => ed.Question!)
                        .ThenInclude(q => q.QuestionOptions)
                .FirstOrDefaultAsync(e => e.ExamId == id);

            if (exam == null || !exam.IsPublished)
            {
                TempData["Error"] = "Đề thi không tồn tại hoặc chưa được phát hành!";
                return RedirectToAction("StudentHistory", "ExamResults");
            }

            int maxTotal = exam.MaxTotalQuestions > 0 ? exam.MaxTotalQuestions.Value : exam.ExamDetails.Count;
            int maxEssay = exam.MaxTotalQuestions > 0 ? exam.MaxEssayQuestions.Value : exam.ExamDetails.Count(e => e.Question?.QuestionType == "Tự luận");
            int maxObjective = maxTotal - maxEssay;

            int seed = account.AccountId * 1000 + exam.ExamId;

            var allEssay = exam.ExamDetails.Where(ed => ed.Question?.QuestionType == "Tự luận").OrderBy(ed => ed.QuestionId).ToList();
            var allObjective = exam.ExamDetails.Where(ed => ed.Question?.QuestionType != "Tự luận").OrderBy(ed => ed.QuestionId).ToList();

            var essayQuestions = ShuffleDeterministic(allEssay, seed).Take(maxEssay).ToList();
            var objectiveQuestions = ShuffleDeterministic(allObjective, seed + 1).Take(maxObjective).ToList();

            var studentSpecificDetails = ShuffleDeterministic(essayQuestions.Concat(objectiveQuestions).ToList(), seed + 2);

            double totalEssayScore = essayQuestions.Sum(ed => ed.MaxScore);
            double scorePerObjective = maxObjective > 0 ? Math.Max(0, (10.0 - totalEssayScore) / maxObjective) : 0;

            int optSeed = seed + 3;
            foreach (var detail in studentSpecificDetails)
            {
                if (detail.Question?.QuestionType != "Tự luận") { detail.MaxScore = scorePerObjective; }
                if (detail.Question?.QuestionOptions != null && detail.Question.QuestionOptions.Any())
                {
                    var sortedOpts = detail.Question.QuestionOptions.OrderBy(o => o.OptionId).ToList();
                    detail.Question.QuestionOptions = ShuffleDeterministic(sortedOpts, optSeed++);
                }
            }

            var examForView = new Exam
            {
                ExamId = exam.ExamId,
                ExamName = exam.ExamName,
                Subject = exam.Subject,
                Duration = exam.Duration,
                ExamDetails = studentSpecificDetails
            };

            ViewBag.ScorePerObjective = scorePerObjective;
            return View(examForView);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SubmitExam(int examId, int tabSwitchCount = 0)
        {
            var currentUsername = User.Identity?.Name;
            var account = await _context.Accounts.AsNoTracking().FirstOrDefaultAsync(a => a.Username == currentUsername);
            if (account == null) return Unauthorized();

            var finalAnswers = new Dictionary<int, int>();
            var finalEssayAnswers = new Dictionary<int, string>();

            foreach (var key in Request.Form.Keys)
            {
                if (key.StartsWith("answers[") && key.EndsWith("]"))
                {
                    var qIdStr = key.Replace("answers[", "").Replace("]", "");
                    if (int.TryParse(qIdStr, out int qId))
                    {
                        string val = Request.Form[key].ToString();
                        if (val.Contains(",")) val = val.Split(',')[0];
                        if (int.TryParse(val, out int optId) && optId > 0) finalAnswers[qId] = optId;
                    }
                }
                else if (key.StartsWith("essayAnswers[") && key.EndsWith("]"))
                {
                    var qIdStr = key.Replace("essayAnswers[", "").Replace("]", "");
                    if (int.TryParse(qIdStr, out int qId))
                    {
                        finalEssayAnswers[qId] = Request.Form[key].ToString();
                    }
                }
            }

            var exam = await _context.Exams.AsNoTracking()
                .Include(e => e.Subject)
                .Include(e => e.ExamDetails!)
                    .ThenInclude(ed => ed.Question)
                        .ThenInclude(q => q!.QuestionOptions)
                .FirstOrDefaultAsync(e => e.ExamId == examId);

            if (exam == null) return NotFound();

            int maxTotal = exam.MaxTotalQuestions > 0 ? exam.MaxTotalQuestions.Value : exam.ExamDetails.Count;
            int maxEssay = exam.MaxTotalQuestions > 0 ? exam.MaxEssayQuestions.Value : exam.ExamDetails.Count(e => e.Question?.QuestionType == "Tự luận");
            int maxObjective = maxTotal - maxEssay;

            int seed = account.AccountId * 1000 + exam.ExamId;

            var allEssay = exam.ExamDetails.Where(ed => ed.Question?.QuestionType == "Tự luận").OrderBy(ed => ed.QuestionId).ToList();
            var allObjective = exam.ExamDetails.Where(ed => ed.Question?.QuestionType != "Tự luận").OrderBy(ed => ed.QuestionId).ToList();

            var essayQuestionsList = ShuffleDeterministic(allEssay, seed).Take(maxEssay).ToList();
            var objectiveQuestionsList = ShuffleDeterministic(allObjective, seed + 1).Take(maxObjective).ToList();

            var studentSpecificDetails = ShuffleDeterministic(essayQuestionsList.Concat(objectiveQuestionsList).ToList(), seed + 2);

            double totalEssayConfigScore = essayQuestionsList.Sum(ed => ed.MaxScore);
            double scorePerObjectiveQuestion = maxObjective > 0 ? Math.Max(0, (10.0 - totalEssayConfigScore) / maxObjective) : 0;

            int correctAnswersCount = 0;
            double totalObjectiveScore = 0;

            foreach (var kvp in finalAnswers)
            {
                var detail = studentSpecificDetails.FirstOrDefault(ed => ed.QuestionId == kvp.Key);
                if (detail != null && detail.Question?.QuestionType == "Trắc nghiệm")
                {
                    var correctOption = detail.Question.QuestionOptions?.FirstOrDefault(o => o.IsCorrect);
                    if (correctOption != null && correctOption.OptionId == kvp.Value)
                    {
                        correctAnswersCount++;
                        totalObjectiveScore += scorePerObjectiveQuestion;
                    }
                }
            }

            totalObjectiveScore = Math.Round(totalObjectiveScore, 2);

            var resultObj = new ExamResult
            {
                ObjectiveScore = totalObjectiveScore,
                Score = totalObjectiveScore,
                StartTime = DateTime.Now.AddMinutes(-exam.Duration),
                SubmitTime = DateTime.Now,
                AccountId = account.AccountId,
                ExamId = exam.ExamId,
                TabSwitchCount = tabSwitchCount
            };
            _context.ExamResults.Add(resultObj);
            await _context.SaveChangesAsync();

            var essayList = new List<EssayAnswer>();
            var studentAnsList = new List<StudentAnswer>();

            foreach (var kvp in finalEssayAnswers)
            {
                if (!string.IsNullOrWhiteSpace(kvp.Value) && kvp.Value != "none")
                    essayList.Add(new EssayAnswer { ResultId = resultObj.ResultId, QuestionId = kvp.Key, AnswerText = kvp.Value });
            }

            foreach (var kvp in finalAnswers)
            {
                studentAnsList.Add(new StudentAnswer { ResultId = resultObj.ResultId, QuestionId = kvp.Key, OptionId = kvp.Value });
            }

            if (essayList.Any()) _context.EssayAnswers.AddRange(essayList);
            if (studentAnsList.Any()) _context.StudentAnswers.AddRange(studentAnsList);
            await _context.SaveChangesAsync();

            ViewBag.ExamName = exam.ExamName;
            ViewBag.SubjectName = exam.Subject?.SubjectName;
            ViewBag.TotalQuestions = maxTotal;
            ViewBag.TotalObjective = maxObjective;
            ViewBag.TotalEssay = maxEssay;
            ViewBag.CorrectCount = correctAnswersCount;
            ViewBag.Score = totalObjectiveScore;
            ViewBag.SubmitTime = resultObj.SubmitTime.Value.ToString("dd/MM/yyyy HH:mm:ss");

            return View("ExamResult");
        }
    }
}