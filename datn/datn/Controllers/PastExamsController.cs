using datn.Data;
using datn.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace datn.Controllers
{
    [Authorize(Roles = "Admin,Teacher")]
    public class PastExamsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public PastExamsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. TRANG DANH SÁCH ĐỀ THI CŨ
        public async Task<IActionResult> Index()
        {
            var pastExams = await _context.PastExams
                .Include(p => p.Subject)
                .Include(p => p.CreatedBy)
                .Include(p => p.PastExamQuestions) 
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            ViewBag.Subjects = await _context.Subjects.ToListAsync();
            return View(pastExams);
        }

        // 2. XỬ LÝ UPLOAD ĐỀ THI TỪ FILE WORD VÀ BÓC TÁCH CÂU HỎI
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ImportFromWord(IFormFile uploadFile, string title, string academicYear, int subjectId, int durationInMinutes)
        {
            if (uploadFile == null || !uploadFile.FileName.EndsWith(".docx"))
            {
                TempData["Error"] = "Vui lòng chọn file Word (.docx) hợp lệ!";
                return RedirectToAction(nameof(Index));
            }

            var parsedQuestions = new List<Question>();

           
            //SỬ DỤNG BỘ LỌC REGEX ĐỂ BÓC TÁCH FILE WORD
            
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

                    // Nhận diện câu hỏi mới
                    if (Regex.IsMatch(text, @"^Câu\s*\d+[\.\:]", RegexOptions.IgnoreCase))
                    {
                        if (currentQuestion != null)
                        {
                            if (!string.IsNullOrEmpty(tempCorrectAns) && tempOptions.ContainsKey(tempCorrectAns))
                                tempOptions[tempCorrectAns].IsCorrect = true;

                            currentQuestion.QuestionType = tempOptions.Count > 0 ? "Trắc nghiệm" : "Tự luận";
                            if (tempOptions.Count > 0) currentQuestion.QuestionOptions = tempOptions.Values.ToList();
                            parsedQuestions.Add(currentQuestion);
                        }

                        string cleanContent = Regex.Replace(text, @"^Câu\s*\d+[\.\:]\s*", "", RegexOptions.IgnoreCase);
                        currentQuestion = new Question { SubjectId = subjectId, Level = "Dễ", Content = cleanContent };
                        tempOptions = new Dictionary<string, QuestionOption>();
                        tempCorrectAns = "";
                    }
                    else if (currentQuestion != null)
                    {
                        var matchLevel = Regex.Match(text, @"Độ\s*khó\s*:\s*(Dễ|Trung\s*bình|Khó)", RegexOptions.IgnoreCase);
                        if (matchLevel.Success)
                        {
                            // Bắt chữ gốc trong file Word
                            string rawLevel = matchLevel.Groups[1].Value.Trim().ToLower();

                            // Viết hoa chữ cái đầu tiên (vd: "khó" -> "Khó")
                            currentQuestion.Level = char.ToUpper(rawLevel[0]) + rawLevel.Substring(1);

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
                                tempOptions[m.Groups[1].Value.ToUpper()] = new QuestionOption { OptionText = m.Groups[2].Value.Trim(), IsCorrect = false };
                            text = Regex.Replace(text, @"([A-D])\.\s*(.*?)(?=(?:[A-D]\.|$))", "").Trim();
                        }

                        if (!string.IsNullOrEmpty(text))
                            currentQuestion.Content += (string.IsNullOrEmpty(currentQuestion.Content) ? "" : "\n") + text;
                    }
                }

                // Add câu cuối cùng
                if (currentQuestion != null)
                {
                    if (!string.IsNullOrEmpty(tempCorrectAns) && tempOptions.ContainsKey(tempCorrectAns))
                        tempOptions[tempCorrectAns].IsCorrect = true;
                    currentQuestion.QuestionType = tempOptions.Count > 0 ? "Trắc nghiệm" : "Tự luận";
                    if (tempOptions.Count > 0) currentQuestion.QuestionOptions = tempOptions.Values.ToList();
                    parsedQuestions.Add(currentQuestion);
                }
            }

            if (!parsedQuestions.Any())
            {
                TempData["Error"] = "Không tìm thấy câu hỏi nào trong file Word. Vui lòng kiểm tra định dạng!";
                return RedirectToAction(nameof(Index));
            }

            
            // TẠO BẢN GHI ĐỀ THI MỚI
            var currentUser = await _context.Accounts.FirstOrDefaultAsync(a => a.Username == User.Identity.Name);

            var newPastExam = new PastExam
            {
                Title = title,
                AcademicYear = academicYear,
                DurationInMinutes = durationInMinutes,
                SubjectId = subjectId,
                CreatedById = currentUser?.AccountId,
                CreatedAt = DateTime.Now
            };
            _context.PastExams.Add(newPastExam);
            await _context.SaveChangesAsync(); // Cần Save để lấy ID của đề thi

            // THUẬT TOÁN ĐỐI CHIẾU KÉP (CÂU HỎI + ĐÁP ÁN) CHỐNG TRÙNG LẶP
            var existingQuestions = await _context.Questions
                .Include(q => q.QuestionOptions)
                .Where(q => q.SubjectId == subjectId)
                .ToListAsync();

            string normalize(string input) => Regex.Replace(input ?? "", @"\s+", "").ToLower();

            int orderIndex = 1;
            int newQCount = 0;
            int reuseQCount = 0;

            foreach (var pq in parsedQuestions)
            {
                pq.CreatedBy = currentUser != null ? currentUser.AccountId : 0;
                var targetContent = normalize(pq.Content);

                // Chuẩn hóa và sắp xếp A-Z tập đáp án của câu hỏi mới
                var newOptionsStr = string.Join("|", pq.QuestionOptions?
                    .Select(o => normalize(o.OptionText))
                    .OrderBy(o => o) ?? new List<string>().OrderBy(o => o));

                Question existingQ = null;

                // Tìm các câu có NỘI DUNG câu hỏi giống
                var potentialMatches = existingQuestions.Where(q => normalize(q.Content) == targetContent).ToList();

                foreach (var oldQ in potentialMatches)
                {
                    // Chuẩn hóa và sắp xếp A-Z tập đáp án của câu hỏi cũ
                    var oldOptionsStr = string.Join("|", oldQ.QuestionOptions?
                        .Select(o => normalize(o.OptionText))
                        .OrderBy(o => o) ?? new List<string>().OrderBy(o => o));

                    // Trùng cả nội dung VÀ tập đáp án
                    if (newOptionsStr == oldOptionsStr)
                    {
                        existingQ = oldQ;
                        break;
                    }
                }

                if (existingQ != null)
                {
                    // TÁI SỬ DỤNG
                    _context.PastExamQuestions.Add(new PastExamQuestion { PastExamId = newPastExam.PastExamId, QuestionId = existingQ.QuestionId, OrderIndex = orderIndex++ });
                    reuseQCount++;
                }
                else
                {
                    // TẠO MỚI (hoặc câu hỏi bị đổi đáp án)
                    _context.Questions.Add(pq);
                    existingQuestions.Add(pq); // Thêm tạm vào để chống trùng nội bộ file

                    _context.PastExamQuestions.Add(new PastExamQuestion { PastExamId = newPastExam.PastExamId, Question = pq, OrderIndex = orderIndex++ });
                    newQCount++;
                }
            }

            await _context.SaveChangesAsync();

            TempData["Success"] = $"Đã tạo Đề thi: {title}. Tổng {newQCount + reuseQCount} câu (Thêm mới: {newQCount}, Tái sử dụng: {reuseQCount}).";
            return RedirectToAction(nameof(Index));
        }

        // XÓA ĐỀ THI CŨ
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var pastExam = await _context.PastExams.FindAsync(id);
            if (pastExam == null) return Json(new { success = false, message = "Không tìm thấy đề thi!" });

            _context.PastExams.Remove(pastExam);
            await _context.SaveChangesAsync();
            return Json(new { success = true, message = "Đã xóa đề thi thành công!" });
        }
        // 4. XEM CHI TIẾT ĐỀ THI (VIEW EXAM)
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            // Kéo toàn bộ dữ liệu: Đề thi -> Bảng trung gian -> Câu hỏi -> Đáp án
            var pastExam = await _context.PastExams
                .Include(p => p.Subject)
                .Include(p => p.CreatedBy)
                .Include(p => p.PastExamQuestions)
                    .ThenInclude(pq => pq.Question)
                        .ThenInclude(q => q.QuestionOptions)
                .FirstOrDefaultAsync(m => m.PastExamId == id);

            if (pastExam == null) return NotFound();

            // Ép sắp xếp lại các câu hỏi theo đúng thứ tự 1, 2, 3... lúc Import từ Word
            pastExam.PastExamQuestions = pastExam.PastExamQuestions.OrderBy(pq => pq.OrderIndex).ToList();

            return View(pastExam);
        }
    }
}