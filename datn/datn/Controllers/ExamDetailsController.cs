using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using datn.Data;
using datn.Models;
//Trang cấu hình ma trận đề thi
namespace datn.Controllers
{
    public class ManualFormInput
    {
        public List<int> SelectedQuestionIds { get; set; } = new List<int>();
        public Dictionary<int, double> QuestionScores { get; set; } = new Dictionary<int, double>();
    }

    [Authorize(Roles = "Admin,Teacher")]
    public class ExamDetailsController : Controller
    {
        private readonly ApplicationDbContext _context;
        public ExamDetailsController(ApplicationDbContext context) { _context = context; }

        public async Task<IActionResult> Index(int examId)
        {
            var exam = await _context.Exams.Include(e => e.Subject).FirstOrDefaultAsync(e => e.ExamId == examId);
            if (exam == null) return NotFound();

            var currentDetails = await _context.ExamDetails.Include(ed => ed.Question).Where(ed => ed.ExamId == examId).OrderBy(ed => ed.QuestionOrder).ToListAsync();
            var assignedIds = currentDetails.Select(ed => ed.QuestionId).ToList();
            ViewBag.AvailableQuestions = await _context.Questions.Where(q => q.SubjectId == exam.SubjectId && !assignedIds.Contains(q.QuestionId)).ToListAsync();
            ViewBag.Exam = exam;

            ViewBag.Chapters = await _context.Chapters.Where(c => c.SubjectId == exam.SubjectId).ToListAsync();

            return View(currentDetails);
        }
        //thêm thủ công
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddManual(int currentExamId, ManualFormInput input)
        {
            var selectedIds = input?.SelectedQuestionIds;
            if (selectedIds == null) return RedirectToAction(nameof(Index), new { examId = currentExamId });

            int currentCount = await _context.ExamDetails.CountAsync(ed => ed.ExamId == currentExamId);
            foreach (var qId in selectedIds)
            {
                if (!await _context.ExamDetails.AnyAsync(ed => ed.ExamId == currentExamId && ed.QuestionId == qId))
                {
                    var q = await _context.Questions.FindAsync(qId);
                    currentCount++;
                    _context.ExamDetails.Add(new ExamDetail
                    {
                        ExamId = currentExamId,
                        QuestionId = qId,
                        QuestionOrder = currentCount,
                        MaxScore = (q.QuestionType == "Tự luận") ? (input.QuestionScores != null && input.QuestionScores.ContainsKey(qId) ? input.QuestionScores[qId] : 2.0) : 0.0
                    });
                }
            }
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index), new { examId = currentExamId });
        }

        //thêm random theo chương,độ khó, hình thức
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddRandom(int currentExamId, int? chapterId, string questionType, int easyQty, int mediumQty, int hardQty)
        {
            if (easyQty <= 0 && mediumQty <= 0 && hardQty <= 0)
            {
                TempData["Error"] = "Vui lòng nhập số lượng câu hỏi cần bơm lớn hơn 0!";
                return RedirectToAction(nameof(Index), new { examId = currentExamId });
            }

            var exam = await _context.Exams.FindAsync(currentExamId);
            var excludedIds = await _context.ExamDetails.Where(ed => ed.ExamId == currentExamId).Select(ed => ed.QuestionId).ToListAsync();
            int currentCount = excludedIds.Count;

            // 1. KIỂM TRA SỐ LƯỢNG TRONG NGÂN HÀNG TRƯỚC KHI THỰC THI
            string errorMessage = "";
            async Task<bool> CheckAvailability(string level, int qty)
            {
                if (qty <= 0) return true;

                var query = _context.Questions.Where(q => q.SubjectId == exam.SubjectId && q.Level == level && !excludedIds.Contains(q.QuestionId));
                if (chapterId.HasValue) query = query.Where(q => q.ChapterId == chapterId.Value);
                if (!string.IsNullOrEmpty(questionType)) query = query.Where(q => q.QuestionType == questionType);

                int availableCount = await query.CountAsync();
                if (availableCount < qty)
                {
                    errorMessage += $"<br/>- Mức <b>{level}</b>: Yêu cầu {qty} câu, nhưng rổ chỉ còn <b>{availableCount}</b> câu phù hợp.";
                    return false;
                }
                return true;
            }

            bool okEasy = await CheckAvailability("Dễ", easyQty);
            bool okMedium = await CheckAvailability("Trung Bình", mediumQty);
            bool okHard = await CheckAvailability("Khó", hardQty);

            // NẾU THIẾU CÂU HỎI -> CHẶN LẠI VÀ BÁO LỖI NGAY LẬP TỨC
            if (!okEasy || !okMedium || !okHard)
            {
                TempData["Error"] = $"Không đủ câu hỏi trong ngân hàng! {errorMessage} <br/><br/><i>Vui lòng nhập thêm câu hỏi hoặc giảm số lượng bốc!</i>";
                return RedirectToAction(nameof(Index), new { examId = currentExamId });
            }

            // 2. NẾU ĐỦ SỐ LƯỢNG -> TIẾN HÀNH BỐC RANDOM VÀO ĐỀ THI
            async Task Pick(string level, int qty)
            {
                if (qty <= 0) return;

                var query = _context.Questions.Where(q => q.SubjectId == exam.SubjectId && q.Level == level && !excludedIds.Contains(q.QuestionId));
                if (chapterId.HasValue) query = query.Where(q => q.ChapterId == chapterId.Value);
                if (!string.IsNullOrEmpty(questionType)) query = query.Where(q => q.QuestionType == questionType);

                var pool = await query.ToListAsync();

                foreach (var q in pool.OrderBy(x => Guid.NewGuid()).Take(qty))
                {
                    currentCount++;
                    _context.ExamDetails.Add(new ExamDetail
                    {
                        ExamId = currentExamId,
                        QuestionId = q.QuestionId,
                        QuestionOrder = currentCount,
                        MaxScore = q.QuestionType == "Tự luận" ? 2.0 : 0.0
                    });
                    excludedIds.Add(q.QuestionId);
                }
            }

            await Pick("Dễ", easyQty);
            await Pick("Trung Bình", mediumQty);
            await Pick("Khó", hardQty);

            await _context.SaveChangesAsync();
            TempData["Success"] = "Đã bơm câu hỏi tự động vào rổ thành công!";
            return RedirectToAction(nameof(Index), new { examId = currentExamId });
        }

        //thêm bằng file word
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ImportFromWord(IFormFile uploadFile, int currentExamId)
        {
            var currentUsername = User.Identity?.Name;
            var currentUser = await _context.Accounts.FirstOrDefaultAsync(a => a.Username == currentUsername);

            if (currentUser == null)
            {
                TempData["Error"] = "Lỗi xác thực: Không tìm thấy thông tin tài khoản của bạn!";
                return RedirectToAction(nameof(Index), new { examId = currentExamId });
            }

            var exam = await _context.Exams.FindAsync(currentExamId);
            var parsedQuestions = new List<Question>();

            using (WordprocessingDocument wordDoc = WordprocessingDocument.Open(uploadFile.OpenReadStream(), false))
            {
                var body = wordDoc.MainDocumentPart.Document.Body;
                Question currentQuestion = null;
                Dictionary<string, QuestionOption> tempOptions = new Dictionary<string, QuestionOption>();
                string tempCorrectAns = "";

                foreach (var paragraph in body.Descendants<Paragraph>())
                {
                    string text = paragraph.InnerText.Trim();
                    if (string.IsNullOrEmpty(text)) continue;

                    if (Regex.IsMatch(text, @"^Câu\s*\d+[\.\:]", RegexOptions.IgnoreCase))
                    {
                        if (currentQuestion != null)
                        {
                            if (!string.IsNullOrEmpty(tempCorrectAns) && tempOptions.ContainsKey(tempCorrectAns))
                            {
                                tempOptions[tempCorrectAns].IsCorrect = true;
                            }
                            currentQuestion.QuestionType = tempOptions.Count > 0 ? "Trắc nghiệm" : "Tự luận";
                            if (tempOptions.Count > 0) currentQuestion.QuestionOptions = tempOptions.Values.ToList();
                            parsedQuestions.Add(currentQuestion);
                        }

                        currentQuestion = new Question
                        {
                            SubjectId = exam.SubjectId,
                            Level = "Nhận biết",
                            Content = "",
                            CreatedBy = currentUser.AccountId,
                            CreatedAt = DateTime.Now
                        };
                        tempOptions = new Dictionary<string, QuestionOption>();
                        tempCorrectAns = "";

                        text = Regex.Replace(text, @"^Câu\s*\d+[\.\:]\s*", "", RegexOptions.IgnoreCase);
                    }

                    if (currentQuestion != null)
                    {
                        var matchLevel = Regex.Match(text, @"Độ\s*khó\s*:\s*(Dễ|Trung\s*bình|Khó|Nhận\s*biết|Thông\s*hiểu|Vận\s*dụng)", RegexOptions.IgnoreCase);
                        if (matchLevel.Success)
                        {
                            currentQuestion.Level = matchLevel.Groups[1].Value.Trim();
                            text = text.Replace(matchLevel.Value, "").Trim();
                        }

                        var matchAns = Regex.Match(text, @"Đáp\s*án\s*:\s*([A-D])", RegexOptions.IgnoreCase);
                        if (matchAns.Success)
                        {
                            tempCorrectAns = matchAns.Groups[1].Value.ToUpper();
                            text = text.Replace(matchAns.Value, "").Trim();
                        }

                        var matchOpts = Regex.Matches(text, @"([A-D])\.\s*(.*?)(?=(?:[A-D]\.|$))");
                        if (matchOpts.Count > 0)
                        {
                            foreach (Match m in matchOpts)
                            {
                                tempOptions[m.Groups[1].Value.ToUpper()] = new QuestionOption { OptionText = m.Groups[2].Value.Trim(), IsCorrect = false };
                            }
                            text = Regex.Replace(text, @"([A-D])\.\s*(.*?)(?=(?:[A-D]\.|$))", "").Trim();
                        }

                        if (!string.IsNullOrEmpty(text))
                        {
                            currentQuestion.Content += (string.IsNullOrEmpty(currentQuestion.Content) ? "" : "\n") + text;
                        }
                    }
                }

                if (currentQuestion != null)
                {
                    if (!string.IsNullOrEmpty(tempCorrectAns) && tempOptions.ContainsKey(tempCorrectAns))
                    {
                        tempOptions[tempCorrectAns].IsCorrect = true;
                    }
                    currentQuestion.QuestionType = tempOptions.Count > 0 ? "Trắc nghiệm" : "Tự luận";
                    if (tempOptions.Count > 0) currentQuestion.QuestionOptions = tempOptions.Values.ToList();
                    parsedQuestions.Add(currentQuestion);
                }
            }

            var existingQuestions = await _context.Questions.Where(q => q.SubjectId == exam.SubjectId).ToListAsync();
            var questionsInExam = await _context.ExamDetails.Where(ed => ed.ExamId == currentExamId).Select(ed => ed.QuestionId).ToListAsync();

            var questionsToInsertToDB = new List<Question>();
            var examDetailsToAdd = new List<ExamDetail>();

            foreach (var pq in parsedQuestions)
            {
                string normalize(string input) => Regex.Replace(input ?? "", @"\s+", "").ToLower();
                string targetContent = normalize(pq.Content);

                var duplicateMatch = existingQuestions.FirstOrDefault(q => normalize(q.Content) == targetContent);

                if (duplicateMatch != null)
                {
                    if (!questionsInExam.Contains(duplicateMatch.QuestionId))
                    {
                        examDetailsToAdd.Add(new ExamDetail { ExamId = currentExamId, QuestionId = duplicateMatch.QuestionId, MaxScore = duplicateMatch.QuestionType == "Tự luận" ? 2.0 : 0.0 });
                        questionsInExam.Add(duplicateMatch.QuestionId);
                    }
                }
                else
                {
                    questionsToInsertToDB.Add(pq);
                    existingQuestions.Add(pq);
                }
            }

            if (questionsToInsertToDB.Any())
            {
                _context.Questions.AddRange(questionsToInsertToDB);
                await _context.SaveChangesAsync();

                foreach (var newQ in questionsToInsertToDB)
                {
                    if (!questionsInExam.Contains(newQ.QuestionId))
                    {
                        examDetailsToAdd.Add(new ExamDetail { ExamId = currentExamId, QuestionId = newQ.QuestionId, MaxScore = newQ.QuestionType == "Tự luận" ? 2.0 : 0.0 });
                        questionsInExam.Add(newQ.QuestionId);
                    }
                }
            }

            if (examDetailsToAdd.Any())
            {
                int currentOrder = await _context.ExamDetails.CountAsync(ed => ed.ExamId == currentExamId);
                foreach (var detail in examDetailsToAdd)
                {
                    detail.QuestionOrder = ++currentOrder;
                    _context.ExamDetails.Add(detail);
                }
                await _context.SaveChangesAsync();
            }

            TempData["Success"] = "Import file thành công, nhận diện chuẩn xác 100%!";
            return RedirectToAction(nameof(Index), new { examId = currentExamId });
        }

        //xóa câu hỏi khỏi ma trận cấu hình đề thi
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveQuestion(int id)
        {
            var detail = await _context.ExamDetails.FindAsync(id);
            if (detail == null)
            {
                return Json(new { success = false, message = "Không tìm thấy câu hỏi trong đề!" });
            }

            _context.ExamDetails.Remove(detail);
            await _context.SaveChangesAsync();

            return Json(new { success = true, message = "Đã xóa câu hỏi khỏi đề thi!" });
        }

        //cập nhật điểm câu tự luận
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateEssayScore(int detailId, double newScore)
        {
            var detail = await _context.ExamDetails.FindAsync(detailId);
            if (detail != null) { detail.MaxScore = newScore; await _context.SaveChangesAsync(); }
            return RedirectToAction(nameof(Index), new { examId = detail.ExamId });
        }

        //thêm câu hỏi bên ngoài
        [HttpPost]
        public async Task<IActionResult> QuickAddQuestion(int examId, string content, string type, string level, string optA, string optB, string optC, string optD, string correctOpt)
        {
            var exam = await _context.Exams.FindAsync(examId);
            if (exam == null) return NotFound();

            string normalize(string input) => Regex.Replace(input ?? "", @"\s+", "").ToLower();
            string targetContent = normalize(content);

            var existingQuestions = await _context.Questions.Where(q => q.SubjectId == exam.SubjectId).ToListAsync();
            var duplicateMatch = existingQuestions.FirstOrDefault(q => normalize(q.Content) == targetContent);

            int questionIdToUse = 0;

            if (duplicateMatch != null)
            {
                questionIdToUse = duplicateMatch.QuestionId;
                TempData["Success"] = "Câu hỏi đã có sẵn trong Ngân hàng, hệ thống đã tự động bốc vào đề!";
            }
            else
            {
                var question = new Question
                {
                    Content = content,
                    QuestionType = type,
                    Level = level,
                    SubjectId = exam.SubjectId,
                    CreatedBy = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "0"),
                    CreatedAt = DateTime.Now
                };

                _context.Questions.Add(question);
                await _context.SaveChangesAsync();
                questionIdToUse = question.QuestionId;

                if (type == "Trắc nghiệm")
                {
                    var options = new[] {
                        new { val = optA, key = "A" }, new { val = optB, key = "B" },
                        new { val = optC, key = "C" }, new { val = optD, key = "D" }
                    };
                    foreach (var o in options)
                    {
                        _context.QuestionOptions.Add(new QuestionOption
                        {
                            QuestionId = questionIdToUse,
                            OptionText = o.val,
                            IsCorrect = (o.key == correctOpt)
                        });
                    }
                    await _context.SaveChangesAsync();
                }
                TempData["Success"] = "Đã thêm câu hỏi mới vào Ngân hàng và đưa vào đề thi!";
            }

            bool isAlreadyInExam = await _context.ExamDetails.AnyAsync(ed => ed.ExamId == examId && ed.QuestionId == questionIdToUse);

            if (!isAlreadyInExam)
            {
                _context.ExamDetails.Add(new ExamDetail
                {
                    ExamId = examId,
                    QuestionId = questionIdToUse,
                    QuestionOrder = (await _context.ExamDetails.CountAsync(e => e.ExamId == examId)) + 1,
                    MaxScore = type == "Tự luận" ? 2.0 : 0.0
                });
                await _context.SaveChangesAsync();
            }
            else
            {
                TempData["Error"] = "Câu hỏi này đã nằm sẵn trong Đề thi hiện tại rồi!";
            }

            return RedirectToAction("Index", new { examId = examId });
        }
    }
}