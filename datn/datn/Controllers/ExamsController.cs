using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using System.IO;
using datn.Data;
using datn.Models;
using System.Security.Claims;

namespace datn.Controllers
{
    [Authorize] 
    public class ExamsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ExamsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // 1. TRANG DANH SÁCH ĐỀ THI
       
        public async Task<IActionResult> Index()
        {
            // Lấy thông tin ID của tài khoản đang đăng nhập hiện tại
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (userIdClaim == null) return View(new List<Exam>());

            int currentUserId = int.Parse(userIdClaim.Value);

            // PHÂN LUỒNG 1: NẾU NGƯỜI ĐANG ĐĂNG NHẬP LÀ SINH VIÊN
            if (User.IsInRole("Student"))
            {
                //Lấy danh sách ClassId mà sinh viên này được xếp lớp
                var studentClassIds = await _context.StudentClass
                    .Where(sc => sc.StudentId == currentUserId)
                    .Select(sc => sc.ClassId)
                    .ToListAsync();

                //Nếu sinh viên chưa được xếp vào bất kỳ lớp nào, trả về danh sách trống luôn
                if (!studentClassIds.Any()) return View(new List<Exam>());

                //Tìm danh sách môn học (SubjectId) được giảng dạy trong các lớp học phần đó
                var studentSubjectIds = await _context.TeacherClass
                    .Where(tc => studentClassIds.Contains(tc.ClassId))
                    .Select(tc => tc.SubjectId)
                    .Distinct()
                    .ToListAsync();

                if (!studentSubjectIds.Any()) return View(new List<Exam>());

                //Lọc đề thi thuộc môn học của lớp sinh viên, TRÙNG MÃ LỚP và đề đó ĐÃ PHÁT HÀNH
                var availableExams = await _context.Exams
                    .Include(e => e.Subject)
                    .Include(e => e.Creator)
                    .Include(e => e.Class)
                    .Where(e => studentSubjectIds.Contains(e.SubjectId)
                             && e.ClassId.HasValue
                             && studentClassIds.Contains(e.ClassId.Value)
                             && e.IsPublished == true)
                    .ToListAsync();

                return View(availableExams);
            }

            // PHÂN LUỒNG 2: NẾU LÀ ADMIN HOẶC GIÁO VIÊN (Cho phép xem để quản lý)
            if (User.IsInRole("Admin") || User.IsInRole("Teacher"))
            {
                var query = _context.Exams
                    .Include(e => e.Subject)
                    .Include(e => e.Creator)
                    .Include(e => e.Class)
                    .AsQueryable();

                // CHỐT CHẶN BẢO MẬT: 
                // Nếu là Giảng viên (Không phải Admin), thì thấy Đề mình tạo + Đề được gán cho Lớp mình dạy
                if (User.IsInRole("Teacher") && !User.IsInRole("Admin"))
                {
                    var teacherClassIds = await _context.TeacherClass
                        .Where(tc => tc.TeacherId == currentUserId)
                        .Select(tc => tc.ClassId)
                        .ToListAsync();

                    query = query.Where(e => e.CreatedBy == currentUserId ||
                                            (e.ClassId.HasValue && teacherClassIds.Contains(e.ClassId.Value)));
                }

                var exams = await query.OrderByDescending(e => e.ExamId).ToListAsync();
                return View(exams);
            }

            // Mặc định an toàn: Nếu không thuộc role nào hợp lệ, trả về danh sách rỗng
            return View(new List<Exam>());
        }

        
        // 2. TRANG TẠO ĐỀ THI MỚI 
        [Authorize(Roles = "Admin,Teacher")]
        public IActionResult Create()
        {
            // Ban đầu chỉ load Môn học. Lớp học sẽ được load bằng AJAX để chống sai sót.
            ViewData["SubjectId"] = new SelectList(_context.Subjects, "SubjectId", "SubjectName");
            return View();
        }

        
        // 2.5 API LẤY DANH SÁCH LỚP THEO MÔN HỌC & GIẢNG VIÊN 
        [HttpGet]
        public async Task<IActionResult> GetClassesBySubject(int subjectId)
        {
            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            if (userIdClaim == null) return Json(new List<object>());

            if (User.IsInRole("Admin"))
            {
                var classes = await _context.TeacherClass
                    .Where(tc => tc.SubjectId == subjectId)
                    .Select(tc => tc.Class).Distinct()
                    .Select(c => new { id = c!.ClassId, text = c.ClassName }).ToListAsync();
                return Json(classes);
            }
            else
            {
                // LỌC CHUẨN: Chỉ lấy lớp MÌNH ĐƯỢC PHÂN CÔNG dạy môn này
                int teacherId = int.Parse(userIdClaim.Value);
                var classes = await _context.TeacherClass
                    .Where(tc => tc.TeacherId == teacherId && tc.SubjectId == subjectId)
                    .Select(tc => tc.Class).Distinct()
                    .Select(c => new { id = c!.ClassId, text = c.ClassName }).ToListAsync();
                return Json(classes);
            }
        }

        
        // 3. XỬ LÝ LƯU ĐỀ THI MỚI 
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin,Teacher")]
        public async Task<IActionResult> Create([Bind("ExamId,ExamName,Duration,FilePath,IsPublished,SubjectId,CreatedBy,StartTime,EndTime,ClassId")] Exam exam)
        {
            ModelState.Remove("Subject");
            ModelState.Remove("Creator");
            ModelState.Remove("Class");

            if (ModelState.IsValid)
            {
                if (exam.StartTime.HasValue && exam.EndTime.HasValue && exam.StartTime >= exam.EndTime)
                {
                    ModelState.AddModelError("", "Thời gian kết thúc bắt buộc phải lớn hơn thời gian bắt đầu thi!");
                    ViewData["SubjectId"] = new SelectList(_context.Subjects, "SubjectId", "SubjectName", exam.SubjectId);
                    return View(exam);
                }

                var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
                exam.CreatedBy = userIdClaim != null ? int.Parse(userIdClaim.Value) : 1;
                exam.IsPublished = false;

                _context.Add(exam);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Khởi tạo Đề thi gốc thành công! Vui lòng thêm câu hỏi trước khi phát hành.";
                return RedirectToAction(nameof(Index));
            }

            ViewData["SubjectId"] = new SelectList(_context.Subjects, "SubjectId", "SubjectName", exam.SubjectId);
            return View(exam);
        }

       
        //  NHÂN BẢN ĐỀ THI KÈM TOÀN BỘ CÂU HỎI SANG LỚP KHÁC
        [HttpPost]
        [Authorize(Roles = "Admin,Teacher")]
        public async Task<IActionResult> CloneExamToClasses(int originalExamId, List<int> targetClassIds)
        {
            if (targetClassIds == null || !targetClassIds.Any())
                return Json(new { success = false, message = "Vui lòng chọn ít nhất 1 lớp để nhân bản!" });

            var originalExam = await _context.Exams.Include(e => e.ExamDetails).FirstOrDefaultAsync(e => e.ExamId == originalExamId);
            if (originalExam == null) return Json(new { success = false, message = "Không tìm thấy đề thi gốc!" });

            var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
            int creatorId = userIdClaim != null ? int.Parse(userIdClaim.Value) : 1;
            int successCount = 0;

            foreach (var classId in targetClassIds)
            {
                if (classId == originalExam.ClassId) continue; // Bỏ qua nếu trùng lớp gốc

                var newExam = new Exam
                {
                    ExamName = originalExam.ExamName,
                    Duration = originalExam.Duration,
                    SubjectId = originalExam.SubjectId,
                    StartTime = originalExam.StartTime,
                    EndTime = originalExam.EndTime,
                    ClassId = classId,
                    CreatedBy = creatorId,
                    MaxTotalQuestions = originalExam.MaxTotalQuestions,
                    MaxEssayQuestions = originalExam.MaxEssayQuestions,
                    IsPublished = false
                };

                _context.Exams.Add(newExam);
                await _context.SaveChangesAsync();

                // NHÂN BẢN TOÀN BỘ CÂU HỎI TỪ ĐỀ GỐC
                if (originalExam.ExamDetails != null && originalExam.ExamDetails.Any())
                {
                    var newDetails = originalExam.ExamDetails.Select(ed => new ExamDetail
                    {
                        ExamId = newExam.ExamId,
                        QuestionId = ed.QuestionId,
                        MaxScore = ed.MaxScore,
                        QuestionOrder = ed.QuestionOrder
                    }).ToList();
                    _context.ExamDetails.AddRange(newDetails);
                }
                successCount++;
            }

            await _context.SaveChangesAsync();
            return Json(new { success = true, message = $"Đã nhân bản Đề thi và {originalExam.ExamDetails?.Count ?? 0} câu hỏi sang {successCount} lớp!" });
        }

        // Hàm hỗ trợ nạp lại Dropdown để code gọn gàng, không bị lặp lại ở hàm POST
        private void LoadDropdownDataForCreateView(Exam exam)
        {
            ViewData["SubjectId"] = new SelectList(_context.Subjects, "SubjectId", "SubjectName", exam.SubjectId);

            if (User.IsInRole("Admin"))
            {
                ViewData["ClassId"] = new SelectList(_context.Class, "ClassId", "ClassName", exam.ClassId);
            }
            else
            {
                var userIdClaim = User.FindFirst(ClaimTypes.NameIdentifier);
                if (userIdClaim != null)
                {
                    int currentTeacherId = int.Parse(userIdClaim.Value);
                    var assignedClassIds = _context.TeacherClass.Where(tc => tc.TeacherId == currentTeacherId).Select(tc => tc.ClassId).Distinct().ToList();
                    var teacherClasses = _context.Class.Where(c => assignedClassIds.Contains(c.ClassId)).ToList();
                    ViewData["ClassId"] = new SelectList(teacherClasses, "ClassId", "ClassName", exam.ClassId);
                }
            }
        }

        // 4. TRANG XEM TRƯỚC ĐỀ THI 
        [Authorize(Roles = "Admin,Teacher")]
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            // Lấy thông tin đề thi và TOÀN BỘ RỔ câu hỏi
            var exam = await _context.Exams
                .Include(e => e.Subject)
                .Include(e => e.Creator)
                .Include(e => e.Class)
                .Include(e => e.ExamDetails!)
                    .ThenInclude(ed => ed.Question)
                        .ThenInclude(q => q!.QuestionOptions)
                .FirstOrDefaultAsync(m => m.ExamId == id);

            if (exam == null) return NotFound();

            // NẾU ĐỀ ĐÃ PHÁT HÀNH & CÓ CẤU HÌNH RÚT CÂU
            if (exam.IsPublished && exam.MaxTotalQuestions > 0 && exam.ExamDetails != null)
            {
                int maxTotal = exam.MaxTotalQuestions.Value;
                int maxEssay = exam.MaxEssayQuestions ?? 0;
                int maxObjective = maxTotal - maxEssay;

                var random = new Random(); // Xóc ngẫu nhiên để mô phỏng

                var allDetails = exam.ExamDetails.ToList();
                var essayQuestions = allDetails.Where(ed => ed.Question?.QuestionType == "Tự luận")
                                               .OrderBy(x => random.Next()).Take(maxEssay).ToList();
                var objectiveQuestions = allDetails.Where(ed => ed.Question?.QuestionType != "Tự luận")
                                                   .OrderBy(x => random.Next()).Take(maxObjective).ToList();

                // Trộn lại thành bộ đề mô phỏng
                var simulatedDetails = essayQuestions.Concat(objectiveQuestions).OrderBy(x => random.Next()).ToList();

                // Chia điểm động để hiển thị cho Giảng viên xem
                double totalEssayScore = essayQuestions.Sum(ed => ed.MaxScore);
                double scorePerObjective = maxObjective > 0 ? Math.Max(0, (10.0 - totalEssayScore) / maxObjective) : 0;

                int order = 1;
                foreach (var detail in simulatedDetails)
                {
                    detail.QuestionOrder = order++;
                    if (detail.Question?.QuestionType != "Tự luận")
                    {
                        detail.MaxScore = scorePerObjective;
                    }
                }

                // Ghi đè rổ câu hỏi bằng Đề mô phỏng để View hiển thị
                exam.ExamDetails = simulatedDetails;

                // Đánh dấu đây là bản mô phỏng để ngoài View có thể hiện thông báo
                ViewBag.IsSimulation = true;
                ViewBag.ScorePerObjective = scorePerObjective;
            }
            else
            {
                // Nếu chưa phát hành, hiển thị toàn bộ Rổ như bình thường
                ViewBag.IsSimulation = false;
            }

            return View(exam);
        }

        // 5. XỬ LÝ XÓA ĐỀ THI ĐỘNG (BẰNG AJAX)
        [HttpPost]
        [Authorize(Roles = "Admin,Teacher")]
        public async Task<IActionResult> Delete(int id)
        {
            var exam = await _context.Exams.FindAsync(id);
            if (exam == null)
            {
                return Json(new { success = false, message = "Đề thi không tồn tại hoặc đã bị xóa trước đó!" });
            }

            try
            {
                var hasResults = await _context.ExamResults.AnyAsync(er => er.ExamId == id);
                if (hasResults)
                {
                    return Json(new { success = false, message = "Không thể xóa! Đề thi này đã có sinh viên tham gia làm bài và ghi nhận điểm số." });
                }

                var examDetails = await _context.ExamDetails.Where(ed => ed.ExamId == id).ToListAsync();
                if (examDetails.Any())
                {
                    _context.ExamDetails.RemoveRange(examDetails);
                }

                _context.Exams.Remove(exam);
                await _context.SaveChangesAsync();

                return Json(new { success = true, message = "Xóa đề thi thành công!" });
            }
            catch (Exception ex)
            {
                var innerMessage = ex.InnerException != null ? ex.InnerException.Message : ex.Message;
                return Json(new { success = false, message = "Lỗi phát sinh từ Database: " + innerMessage });
            }
        }

        [HttpPost]
        public async Task<IActionResult> Publish(int id)
        {
            int maxTotal = 0;
            int maxEssay = 0;

            if (Request.HasFormContentType)
            {
                int.TryParse(Request.Form["maxTotal"], out maxTotal);
                int.TryParse(Request.Form["maxEssay"], out maxEssay);
            }

            var exam = await _context.Exams
                .Include(e => e.ExamDetails)
                .FirstOrDefaultAsync(e => e.ExamId == id);

            if (exam == null) return Json(new { success = false, message = "Không tìm thấy đề thi!" });

            
            // Chỉ lưu Cấu hình rút câu hỏi vào Database để lát nữa sinh viên thi sẽ dùng
            if (maxTotal > 0)
            {
                exam.MaxTotalQuestions = maxTotal;
                exam.MaxEssayQuestions = maxEssay;
            }

            exam.IsPublished = true;

            //  ĐẨY TOÀN BỘ RỔ VÀO KHO ĐỀ CŨ ĐỂ SAU NÀY LẤY LẠI
            bool existsInArchive = await _context.PastExams.AnyAsync(p => p.Title == exam.ExamName && p.SubjectId == exam.SubjectId);
            if (!existsInArchive)
            {
                var pastExam = new PastExam
                {
                    Title = exam.ExamName,
                    AcademicYear = $"Năm học {DateTime.Now.Year} - {DateTime.Now.Year + 1}",
                    DurationInMinutes = exam.Duration,
                    CreatedAt = DateTime.Now,
                    SubjectId = exam.SubjectId,
                    CreatedById = exam.CreatedBy
                };
                _context.PastExams.Add(pastExam);
                await _context.SaveChangesAsync();

                if (exam.ExamDetails != null && exam.ExamDetails.Any())
                {
                    var pastQuestionsList = new List<PastExamQuestion>();
                    int pastOrder = 1;
                    foreach (var detail in exam.ExamDetails)
                    {
                        pastQuestionsList.Add(new PastExamQuestion
                        {
                            PastExamId = pastExam.PastExamId,
                            QuestionId = detail.QuestionId,
                            OrderIndex = pastOrder++
                        });
                    }
                    _context.PastExamQuestions.AddRange(pastQuestionsList);
                }
            }

            await _context.SaveChangesAsync();
            return Json(new { success = true, message = "Đã chốt cấu hình sinh đề và phát hành thành công!" });
        }

        // CHỈNH SỬA THÔNG TIN ĐỀ THI (GET)
        [HttpGet]
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var exam = await _context.Exams.FindAsync(id);
            if (exam == null) return NotFound();

            // 🌟 CHẶN TỪ TRONG TRỨNG: Đề đã phát hành thì cấm sửa
            if (exam.IsPublished)
            {
                TempData["Error"] = "Đề thi đã phát hành, không thể chỉnh sửa!";
                return RedirectToAction(nameof(Index));
            }

            // Đổ dữ liệu Lớp và Môn ra View (Môn sẽ bị khóa (readonly) ở giao diện để chống lỗi)
            ViewData["SubjectId"] = new SelectList(await _context.Subjects.ToListAsync(), "SubjectId", "SubjectName", exam.SubjectId);
            ViewData["ClassId"] = new SelectList(await _context.Class.ToListAsync(), "ClassId", "ClassName", exam.ClassId);

            return View(exam);
        }

        
        // LƯU CẬP NHẬT ĐỀ THI (POST)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("ExamId,ExamName,Duration,MaxTotalQuestions,MaxEssayQuestions,StartTime,EndTime,ClassId")] Exam exam)
        {
            if (id != exam.ExamId) return NotFound();

            // Bỏ qua validate các trường khóa ngoại phức tạp
            ModelState.Remove("Subject");
            ModelState.Remove("Class");
            ModelState.Remove("Creator");
            ModelState.Remove("ExamDetails");
            ModelState.Remove("ExamResults");

            if (ModelState.IsValid)
            {
                try
                {
                    // Truy vấn lại đề thi cũ từ DB
                    var existingExam = await _context.Exams.FirstOrDefaultAsync(e => e.ExamId == id);
                    if (existingExam == null || existingExam.IsPublished)
                    {
                        TempData["Error"] = "Cập nhật thất bại: Đề không tồn tại hoặc đã bị khóa phát hành!";
                        return RedirectToAction(nameof(Index));
                    }

                    // Chỉ cập nhật những trường được phép (Bảo tồn SubjectId, CreatedBy, IsPublished, FilePath)
                    existingExam.ExamName = exam.ExamName;
                    existingExam.Duration = exam.Duration;
                    existingExam.MaxTotalQuestions = exam.MaxTotalQuestions;
                    existingExam.MaxEssayQuestions = exam.MaxEssayQuestions;
                    existingExam.StartTime = exam.StartTime;
                    existingExam.EndTime = exam.EndTime;
                    existingExam.ClassId = exam.ClassId;

                    _context.Update(existingExam);
                    await _context.SaveChangesAsync();

                    TempData["Success"] = "Đã cập nhật thông tin đề thi thành công!";
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateConcurrencyException)
                {
                    TempData["Error"] = "Đã có lỗi hệ thống xảy ra khi lưu dữ liệu!";
                }
            }

            // Nếu lỗi form, load lại danh sách
            ViewData["SubjectId"] = new SelectList(await _context.Subjects.ToListAsync(), "SubjectId", "SubjectName", exam.SubjectId);
            ViewData["ClassId"] = new SelectList(await _context.Class.ToListAsync(), "ClassId", "ClassName", exam.ClassId);
            return View(exam);
        }

        // 7. XUẤT FILE WORD ĐỀ THI (.DOCX) - BAO GỒM CẢ MÔ PHỎNG NẾU ĐÃ PHÁT HÀNH
        [HttpGet]
        [Authorize(Roles = "Admin,Teacher")]
        public async Task<IActionResult> ExportWord(int id)
        {
            var exam = await _context.Exams
                .Include(e => e.Subject)
                .Include(e => e.Class)
                .Include(e => e.ExamDetails!)
                    .ThenInclude(ed => ed.Question)
                        .ThenInclude(q => q!.QuestionOptions)
                .FirstOrDefaultAsync(m => m.ExamId == id);

            if (exam == null) return NotFound();

            // 🌟 LẤY ĐỀ 
            var exportDetails = new List<ExamDetail>();
            if (exam.IsPublished && exam.MaxTotalQuestions > 0 && exam.ExamDetails != null)
            {
                int maxTotal = exam.MaxTotalQuestions.Value;
                int maxEssay = exam.MaxEssayQuestions ?? 0;
                int maxObj = maxTotal - maxEssay;

                var random = new Random();
                var allDetails = exam.ExamDetails.ToList();
                var essayQs = allDetails.Where(ed => ed.Question?.QuestionType == "Tự luận").OrderBy(x => random.Next()).Take(maxEssay).ToList();
                var objQs = allDetails.Where(ed => ed.Question?.QuestionType != "Tự luận").OrderBy(x => random.Next()).Take(maxObj).ToList();

                exportDetails = essayQs.Concat(objQs).OrderBy(x => random.Next()).ToList();
            }
            else
            {
                exportDetails = exam.ExamDetails?.OrderBy(ed => ed.QuestionOrder).ToList() ?? new List<ExamDetail>();
            }

            // 🌟 TIẾN HÀNH "VẼ" FILE WORD
            using (MemoryStream mem = new MemoryStream())
            {
                using (WordprocessingDocument wordDocument = WordprocessingDocument.Create(mem, WordprocessingDocumentType.Document))
                {
                    MainDocumentPart mainPart = wordDocument.AddMainDocumentPart();
                    mainPart.Document = new Document(new Body());
                    Body body = mainPart.Document.Body;

                    // --- HEADER ĐỀ THI ---
                    Paragraph headerPara = body.AppendChild(new Paragraph());
                    headerPara.PrependChild(new ParagraphProperties(new Justification() { Val = JustificationValues.Center })); // Căn giữa

                    Run headerRun = headerPara.AppendChild(new Run());
                    headerRun.PrependChild(new RunProperties(new Bold(), new FontSize() { Val = "28" })); // In đậm, cỡ 14pt (28 nửa pt)

                    headerRun.AppendChild(new Text("HỆ THỐNG QUẢN LÝ THI STU"));
                    headerRun.AppendChild(new Break());
                    headerRun.AppendChild(new Text($"ĐỀ THI: {exam.ExamName.ToUpper()}"));
                    headerRun.AppendChild(new Break());
                    headerRun.AppendChild(new Text($"Môn học: {exam.Subject?.SubjectName}"));
                    headerRun.AppendChild(new Break());
                    headerRun.AppendChild(new Text($"Thời gian làm bài: {exam.Duration} phút"));

                    body.AppendChild(new Paragraph(new Run(new Break()))); // Dòng trắng

                    // --- DANH SÁCH CÂU HỎI ---
                    int qIndex = 1;
                    foreach (var detail in exportDetails)
                    {
                        var q = detail.Question;
                        if (q == null) continue;

                        // Câu hỏi
                        Paragraph qPara = body.AppendChild(new Paragraph());
                        Run qTitleRun = qPara.AppendChild(new Run(new Text($"Câu {qIndex}: ")));
                        qTitleRun.PrependChild(new RunProperties(new Bold())); 
                        qPara.AppendChild(new Run(new Text(q.Content)));

                        // Các đáp án (Nếu là trắc nghiệm)
                        if (q.QuestionType == "Trắc nghiệm" && q.QuestionOptions != null)
                        {
                            char prefix = 'A';
                            foreach (var opt in q.QuestionOptions)
                            {
                                Paragraph optPara = body.AppendChild(new Paragraph());
                                optPara.PrependChild(new ParagraphProperties(new Indentation() { Left = "720" })); 

                                Run optRun = optPara.AppendChild(new Run(new Text($"{prefix}. ")));
                                optRun.PrependChild(new RunProperties(new Bold()));
                                optPara.AppendChild(new Run(new Text(opt.OptionText)));

                                prefix++;
                            }
                        }
                        // Nếu là Tự luận
                        else if (q.QuestionType == "Tự luận")
                        {
                            Paragraph essayPara = body.AppendChild(new Paragraph(new Run(new Text("[Phần tự luận - Thí sinh tự làm bài ra giấy thi]"))));
                            essayPara.PrependChild(new ParagraphProperties(new Italic())); 
                            for (int i = 0; i < 3; i++) body.AppendChild(new Paragraph()); 
                        }

                        body.AppendChild(new Paragraph()); 
                        qIndex++;
                    }

                    
                    body.AppendChild(new Paragraph(new Run(new Break())));
                    Paragraph footerPara = body.AppendChild(new Paragraph(new Run(new Text("--- HẾT ---"))));
                    footerPara.PrependChild(new ParagraphProperties(new Justification() { Val = JustificationValues.Center }, new Bold()));
                }

                // Trả file về cho trình duyệt tải xuống
                string fileName = $"DeThi_{exam.ExamId}_{DateTime.Now:yyyyMMdd}.docx";
                return File(mem.ToArray(), "application/vnd.openxmlformats-officedocument.wordprocessingml.document", fileName);
            }
        }
    }
}