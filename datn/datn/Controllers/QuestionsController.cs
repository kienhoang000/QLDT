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
    public class QuestionsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public QuestionsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. TRANG DANH SÁCH CÂU HỎI
        public async Task<IActionResult> Index()
        {
            // Lấy danh sách câu hỏi kèm theo thông tin Môn học và người tạo (Account)
            var questions = await _context.Questions
                .Include(q => q.Subject)
                .Include(q => q.Creator)
                .Include(q => q.Chapter)
                .ToListAsync();
            ViewBag.Subjects = await _context.Subjects.ToListAsync();
            return View(questions);
        }

        // 2.LẤY CHƯƠNG THEO MÔN HỌC
        [HttpGet]
        public async Task<IActionResult> GetChaptersBySubject(int subjectId)
        {
            var chapters = await _context.Chapters
                .Where(c => c.SubjectId == subjectId)
                .Select(c => new { value = c.ChapterId, text = c.ChapterName })
                .ToListAsync();
            return Json(chapters);
        }

        // 3. TRANG THÊM MỚI CÂU HỎI 
        public IActionResult Create()
        {
            // Gửi danh sách môn học sang giao diện để làm dropdown select
            ViewData["SubjectId"] = new SelectList(_context.Subjects, "SubjectId", "SubjectName");
            return View();
        }
        // 4. XỬ LÝ LƯU CÂU HỎI MỚI VÀO DATABASE (POST)
        [HttpPost]
        [ValidateAntiForgeryToken]
        // Bỏ CreatedBy ra khỏi Bind để bảo mật, ta sẽ tự gán ở server
        public async Task<IActionResult> Create([Bind("QuestionId,Content,Level,QuestionType,SubjectId,ChapterId")] Question question)
        {
            // GỠ LỖI(Bắt buộc phải có để form chịu lưu)
            ModelState.Remove("Subject");
            ModelState.Remove("Chapter");
            ModelState.Remove("Creator");
            ModelState.Remove("QuestionOptions");
            ModelState.Remove("ExamDetails");

            if (ModelState.IsValid)
            {
                // Lấy ID người dùng đang đăng nhập để gán vào CreatedBy
                var currentUsername = User.Identity?.Name;
                var currentUser = await _context.Accounts.FirstOrDefaultAsync(a => a.Username == currentUsername);
                if (currentUser != null)
                {
                    question.CreatedBy = currentUser.AccountId;
                }

                question.CreatedAt = DateTime.Now; // Tự động lưu thời gian tạo
                _context.Add(question);
                await _context.SaveChangesAsync();

                TempData["Success"] = "Đã soạn câu hỏi mới thành công!";
                return RedirectToAction(nameof(Index));
            }

            // Nếu có lỗi, trả lại giao diện và nạp lại môn học
            ViewData["SubjectId"] = new SelectList(_context.Subjects, "SubjectId", "SubjectName", question.SubjectId);
            return View(question);
        }
        // 4.5 TRANG SỬA CÂU HỎI (GET + POST)
        [HttpGet]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var question = await _context.Questions.FindAsync(id);
            if (question == null) return NotFound();

            // Nạp dữ liệu dropdown cho giao diện
            ViewData["SubjectId"] = new SelectList(await _context.Subjects.ToListAsync(), "SubjectId", "SubjectName", question.SubjectId);
            return View(question);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("QuestionId,Content,Level,QuestionType,SubjectId,ChapterId")] Question question)
        {
            if (id != question.QuestionId) return NotFound();

            // Bỏ các validation thừa y như lúc Create
            ModelState.Remove("Subject");
            ModelState.Remove("Chapter");
            ModelState.Remove("Creator");
            ModelState.Remove("QuestionOptions");
            ModelState.Remove("ExamDetails");

            if (ModelState.IsValid)
            {
                try
                {
                    // Lấy câu hỏi cũ lên để giữ nguyên thông tin CreatedBy và CreatedAt
                    var existingQuestion = await _context.Questions.FindAsync(id);
                    if (existingQuestion == null) return NotFound();

                    existingQuestion.Content = question.Content;
                    existingQuestion.Level = question.Level;
                    existingQuestion.QuestionType = question.QuestionType;
                    existingQuestion.SubjectId = question.SubjectId;
                    existingQuestion.ChapterId = question.ChapterId;

                    _context.Update(existingQuestion);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    TempData["Error"] = "Đã có lỗi hệ thống xảy ra khi lưu dữ liệu!";
                    return RedirectToAction(nameof(Index));
                }
                TempData["Success"] = "Đã cập nhật câu hỏi thành công!";
                return RedirectToAction(nameof(Index));
            }

            ViewData["SubjectId"] = new SelectList(await _context.Subjects.ToListAsync(), "SubjectId", "SubjectName", question.SubjectId);
            return View(question);
        }

        // 5. XÓA CÂU HỎI 
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var question = await _context.Questions
                .Include(q => q.QuestionOptions)
                .Include(q => q.ExamDetails)
                .FirstOrDefaultAsync(q => q.QuestionId == id);

            if (question == null)
            {
                return Json(new { success = false, message = "Không tìm thấy câu hỏi!" });
            }

            try
            {
                if (question.QuestionOptions != null && question.QuestionOptions.Any())
                    _context.QuestionOptions.RemoveRange(question.QuestionOptions);

                if (question.ExamDetails != null && question.ExamDetails.Any())
                    _context.ExamDetails.RemoveRange(question.ExamDetails);

                _context.Questions.Remove(question);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Đã xóa câu hỏi thành công!" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Lỗi khi xóa: " + ex.Message });
            }
        }

        // 6. IMPORT CÂU HỎI TỪ FILE WORD
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ImportFromWord(IFormFile uploadFile, int subjectId)
        {
            if (uploadFile == null || !uploadFile.FileName.EndsWith(".docx"))
            {
                TempData["Error"] = "Vui lòng chọn file Word (.docx) hợp lệ!";
                return RedirectToAction(nameof(Index));
            }

            var currentUsername = User.Identity?.Name;
            var currentUser = await _context.Accounts.FirstOrDefaultAsync(a => a.Username == currentUsername);
            if (currentUser == null)
            {
                TempData["Error"] = "Không xác định được danh tính tài khoản. Vui lòng đăng nhập lại!";
                return RedirectToAction(nameof(Index));
            }

            //Lấy sẵn toàn bộ chương của môn học này lên RAM để đối chiếu siêu tốc
            var subjectChapters = await _context.Chapters
                .Where(c => c.SubjectId == subjectId)
                .ToListAsync();

            var parsedQuestions = new List<Question>();

            // 1. ĐỌC FILE WORD BẰNG BỘ MÁY SIÊU TỐC VÀ REGEX THÔNG MINH
            using (WordprocessingDocument wordDoc = WordprocessingDocument.Open(uploadFile.OpenReadStream(), false))
            {
                var body = wordDoc.MainDocumentPart.Document.Body;
                Question currentQuestion = null;
                Dictionary<string, QuestionOption> tempOptions = new Dictionary<string, QuestionOption>();
                string tempCorrectAns = "";

                //BIẾN THEO DÕI: Ghi nhớ ID của chương đang được đọc tới
                int? currentChapterId = null;

                foreach (var paragraph in body.Descendants<Paragraph>())
                {
                    string text = paragraph.InnerText.Trim();
                    if (string.IsNullOrEmpty(text)) continue;

                    //NHẬN DIỆN CHƯƠNG (Bắt "Chương 1", "CHƯƠNG 2: Tổng quan"...)
                    var matchChapter = Regex.Match(text, @"^CHƯƠNG\s*(\d+)", RegexOptions.IgnoreCase);
                    if (matchChapter.Success)
                    {
                        // Chốt lại câu hỏi cuối cùng của chương trước (nếu đang đọc dở)
                        if (currentQuestion != null)
                        {
                            if (!string.IsNullOrEmpty(tempCorrectAns) && tempOptions.ContainsKey(tempCorrectAns))
                                tempOptions[tempCorrectAns].IsCorrect = true;

                            currentQuestion.QuestionType = tempOptions.Count > 0 ? "Trắc nghiệm" : "Tự luận";
                            if (tempOptions.Count > 0) currentQuestion.QuestionOptions = tempOptions.Values.ToList();
                            parsedQuestions.Add(currentQuestion);
                            currentQuestion = null;
                        }

                        // Lấy con số của chương
                        string chapterNumStr = int.Parse(matchChapter.Groups[1].Value).ToString();

                        // Tìm trong DB xem môn này có chương nào khớp với số này không
                        var foundChapter = subjectChapters.FirstOrDefault(c =>
                            Regex.IsMatch(c.ChapterName, $@"^CHƯƠNG\s*{chapterNumStr}\b", RegexOptions.IgnoreCase));

                        // Cập nhật thẻ ghi nhớ (Nếu Word có Chương 5 mà DB chưa có, hệ thống sẽ để Null an toàn)
                        currentChapterId = foundChapter?.ChapterId;

                        continue;
                    }

                    // NHẬN DIỆN CÂU HỎI NHƯ BÌNH THƯỜNG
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

                        string cleanContent = Regex.Replace(text, @"^Câu\s*\d+[\.\:]\s*", "", RegexOptions.IgnoreCase);

                        currentQuestion = new Question
                        {
                            SubjectId = subjectId,
                            ChapterId = currentChapterId, //LIÊN KẾT CÂU HỎI VÀO CHƯƠNG ĐANG ĐƯỢC NHỚ
                            Level = "Nhận biết",
                            Content = cleanContent,
                            CreatedBy = currentUser.AccountId,
                            CreatedAt = DateTime.Now
                        };

                        tempOptions = new Dictionary<string, QuestionOption>();
                        tempCorrectAns = "";
                    }
                    else if (currentQuestion != null)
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

                // Chốt câu hỏi cuối cùng của toàn bộ file Word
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

            // 2. BỘ LỌC CHỐNG TRÙNG LẶP KÉP (CÂU HỎI + ĐÁP ÁN) TRONG NGÂN HÀNG
            var existingQuestions = await _context.Questions
                .Include(q => q.QuestionOptions)
                .Where(q => q.SubjectId == subjectId).ToListAsync();

            var questionsToInsert = new List<Question>();
            int duplicateCount = 0;

            string normalize(string input) => Regex.Replace(input ?? "", @"\s+", "").ToLower();

            foreach (var pq in parsedQuestions)
            {
                var targetContent = normalize(pq.Content);
                var newOptionsStr = string.Join("|", pq.QuestionOptions?
                    .Select(o => normalize(o.OptionText))
                    .OrderBy(o => o) ?? new List<string>().OrderBy(o => o));

                bool isDuplicate = false;
                var potentialMatches = existingQuestions.Where(q => normalize(q.Content) == targetContent).ToList();

                foreach (var oldQ in potentialMatches)
                {
                    var oldOptionsStr = string.Join("|", oldQ.QuestionOptions?
                        .Select(o => normalize(o.OptionText))
                        .OrderBy(o => o) ?? new List<string>().OrderBy(o => o));

                    if (newOptionsStr == oldOptionsStr)
                    {
                        isDuplicate = true;
                        break;
                    }
                }

                if (!isDuplicate)
                {
                    questionsToInsert.Add(pq);
                    existingQuestions.Add(pq);
                }
                else
                {
                    duplicateCount++;
                }
            }

            // 3. CHỈ LƯU NHỮNG CÂU MỚI HOÀN TOÀN
            if (questionsToInsert.Any())
            {
                _context.Questions.AddRange(questionsToInsert);
                await _context.SaveChangesAsync();
            }

            // Xuất thông báo thông minh
            string successMsg = $"Đã Import thành công {questionsToInsert.Count} câu hỏi mới vào ngân hàng.";
            if (duplicateCount > 0) successMsg += $" (Bỏ qua {duplicateCount} câu trùng lặp)";

            TempData["Success"] = successMsg;
            return RedirectToAction(nameof(Index));
        }
    }
}