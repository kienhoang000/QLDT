using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using datn.Data;
using datn.Models;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System;

namespace datn.Controllers
{
    public class AIChatController : Controller
    {
        private readonly string _geminiApiKey = "AIzaSyBUUTplsQnnmK7SpzPTapWDcVyKzDIfKR4";
        private readonly ApplicationDbContext _context;

        public AIChatController(ApplicationDbContext context)
        {
            _context = context;
        }

        [HttpPost]
        public async Task<IActionResult> Ask([FromBody] ChatRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Message))
                return Json(new { success = false, message = "Bạn chưa nhập câu hỏi." });

            string systemPrompt = @"Bạn là 'Trợ lý học tập STU', tích hợp trên hệ thống STU Portal.
                                    Bạn có quyền truy cập dữ liệu trực tiếp từ hệ thống SQL Server thông qua các công cụ (Tools) được cung cấp.
                                    Khi người dùng hỏi về: thống kê tổng quát, lớp học phần, sĩ số sinh viên, danh sách môn, giảng viên phân công, hay điểm số kỷ lục...bạn BẮT BUỘC phải chọn và gọi công cụ tương ứng để lấy dữ liệu thực tế trước khi trả lời.
                                    Xưng hô: Gọi mình là 'Mình', gọi người dùng là 'Bạn' hoặc 'Sinh viên'. Trả lời định dạng ngắn gọn, trực quan bằng HTML (thẻ <b>, <br>, <ul>, <li>).";

          
            // ĐỊNH NGHĨA KHAI BÁO TOÀN BỘ CÔNG CỤ (TOOLS) CHO AI ĐỌC
            var tools = new[]
            {
    new {
        function_declarations = new[]
        {
            new {
                name = "GetSystemOverallStatistics",
                description = "Lấy số lượng thống kê tổng quát của hệ thống bao gồm: Tổng số tài khoản, tổng số lớp học, tổng số đề thi, và câu hỏi.",
                parameters = (object)null // Thêm dòng này để đồng nhất cấu trúc mảng
            },
            new {
                name = "GetAllSubjects",
                description = "Lấy danh sách tất cả các môn học hiện có trên hệ thống.",
                parameters = (object)null 
            },
            new {
                name = "GetHighestScoreOfSubject",
                description = "Tìm kiếm kỷ lục điểm số cao nhất của một môn học cụ thể dựa vào tên môn từ bảng điểm.",
                parameters = (object)new {
                    type = "OBJECT",
                    properties = new {
                        subjectName = new { type = "STRING", description = "Tên môn học (ví dụ: Cấu trúc dữ liệu, Lập trình C#)" }
                    },
                    required = new[] { "subjectName" }
                }
            },
            new {
                name = "GetClassStudentCountAndTeacher",
                description = "Truy vấn thông tin chi tiết của một lớp học phần dựa vào tên lớp: bao gồm sĩ số sinh viên hiện tại và tên giảng viên đang phụ trách giảng dạy lớp đó.",
                parameters = (object)new {
                    type = "OBJECT",
                    properties = new {
                        className = new { type = "STRING", description = "Tên lớp học phần cần tra cứu (ví dụ: Cấu trúc dữ liệu 2, Nhập môn lập trình 1)" }
                    },
                    required = new[] { "className" }
                }
            }
        }
    }
};

            var payload = new
            {
                system_instruction = new { parts = new[] { new { text = systemPrompt } } },
                contents = new[] { new { role = "user", parts = new[] { new { text = request.Message } } } },
                tools = tools
            };

            return await ExecuteGeminiWorkflow(payload, tools);
        }

        private async Task<IActionResult> ExecuteGeminiWorkflow(object payload, object toolsCnf)
        {
            string jsonPayload = JsonSerializer.Serialize(payload);
            string url = $"https://generativelanguage.googleapis.com/v1beta/models/gemini-2.5-flash:generateContent?key={_geminiApiKey}";

            using (var client = new HttpClient())
            {
                var content = new StringContent(jsonPayload, Encoding.UTF8, "application/json");
                var response = await client.PostAsync(url, content);

                if (!response.IsSuccessStatusCode)
                {
                    var errorDetail = await response.Content.ReadAsStringAsync();
                    return Json(new { success = false, message = $"Lỗi kết nối AI: {errorDetail}" });
                }

                var responseString = await response.Content.ReadAsStringAsync();
                using (JsonDocument doc = JsonDocument.Parse(responseString))
                {
                    var root = doc.RootElement;
                    var firstCandidate = root.GetProperty("candidates")[0];
                    var contentObj = firstCandidate.GetProperty("content");
                    var firstPart = contentObj.GetProperty("parts")[0];

                    // TRƯỜNG HỢP A: AI yêu cầu thực thi Function Calling (Đọc Database)
                    if (firstPart.TryGetProperty("functionCall", out JsonElement functionCallObj))
                    {
                        string functionName = functionCallObj.GetProperty("name").GetString();
                        object dbResult = null;

                        if (functionName == "GetSystemOverallStatistics")
                        {
                            dbResult = await GetSystemOverallStatistics();
                        }
                        else if (functionName == "GetAllSubjects")
                        {
                            dbResult = await GetAllSubjects();
                        }
                        else if (functionName == "GetHighestScoreOfSubject")
                        {
                            var args = functionCallObj.GetProperty("args");
                            dbResult = await GetHighestScoreOfSubject(args.GetProperty("subjectName").GetString());
                        }
                        else if (functionName == "GetClassStudentCountAndTeacher")
                        {
                            var args = functionCallObj.GetProperty("args");
                            dbResult = await GetClassStudentCountAndTeacher(args.GetProperty("className").GetString());
                        }

                        var secondaryPayload = new
                        {
                            system_instruction = payload.GetType().GetProperty("system_instruction")?.GetValue(payload),
                            contents = new object[]
                            {
                                ((System.Array)payload.GetType().GetProperty("contents").GetValue(payload)).GetValue(0),
                                new { role = "model", parts = new[] { new { functionCall = new { name = functionName, args = functionCallObj.GetProperty("args") } } } },
                                new { role = "tool", parts = new[] { new { functionResponse = new { name = functionName, response = new { output = dbResult } } } } }
                            },
                            tools = toolsCnf
                        };

                        return await ExecuteGeminiWorkflow(secondaryPayload, toolsCnf);
                    }

                    // TRƯỜNG HỢP B: Nhận câu trả lời hoàn chỉnh từ AI
                    if (firstPart.TryGetProperty("text", out JsonElement textObj))
                    {
                        return Json(new { success = true, reply = textObj.GetString() });
                    }
                }
            }

            return Json(new { success = false, message = "Không nhận được phản hồi từ hệ thống AI." });
        }

        private async Task<object> GetSystemOverallStatistics()
        {
            var totalAccounts = await _context.Accounts.CountAsync();
            var totalClasses = await _context.Class.CountAsync();
            var totalExams = await _context.Exams.CountAsync();
            var totalQuestions = await _context.Questions.CountAsync();

            return new
            {
                TotalUsers = totalAccounts,
                TotalClasses = totalClasses,
                TotalExams = totalExams,
                TotalQuestionsInBank = totalQuestions
            };
        }

        private async Task<object> GetAllSubjects()
        {
            var subjectList = await _context.Subjects.Select(s => s.SubjectName).ToListAsync();
            return new { CurrentSubjects = subjectList };
        }

        private async Task<object> GetHighestScoreOfSubject(string subjectName)
        {
            var targetSubject = await _context.Subjects
                .FirstOrDefaultAsync(s => s.SubjectName.Contains(subjectName));

            if (targetSubject == null) return new { Status = "Không tìm thấy môn học này." };

            var examIds = await _context.Exams
                .Where(e => e.SubjectId == targetSubject.SubjectId).Select(e => e.ExamId).ToListAsync();

            if (!examIds.Any()) return new { SubjectName = targetSubject.SubjectName, Status = "Chưa tổ chức thi." };

            var highestScore = await _context.ExamResults
                .Where(er => examIds.Contains(er.ExamId)).MaxAsync(er => (double?)er.Score) ?? 0.0;

            return new { SubjectName = targetSubject.SubjectName, RecordScore = highestScore, Status = "Success" };
        }

        // AI đọc thông tin Sĩ số lớp và Giảng viên phụ trách thông qua ClassId
        private async Task<object> GetClassStudentCountAndTeacher(string className)
        {
            // Tìm lớp học phần theo tên
            var targetClass = await _context.Class
                .FirstOrDefaultAsync(c => c.ClassName.Contains(className));

            if (targetClass == null) return new { Status = $"Không tìm thấy lớp nào tên là '{className}'." };

            // 1. Đếm sĩ số sinh viên thuộc lớp này từ bảng StudentClass
            var studentCount = await _context.StudentClass
                .Where(sc => sc.ClassId == targetClass.ClassId).CountAsync();

            // 2. Tìm giảng viên phụ trách từ bảng TeacherClass
            var teacherName = await _context.TeacherClass
                .Include(tc => tc.Teacher)
                .Where(tc => tc.ClassId == targetClass.ClassId)
                .Select(tc => tc.Teacher!.FullName)
                .FirstOrDefaultAsync() ?? "Chưa phân công giảng viên";

            return new
            {
                ClassName = targetClass.ClassName,
                TotalStudents = studentCount,
                AssignedTeacher = teacherName,
                Status = "Success"
            };
        }
    }

    public class ChatRequest { public string Message { get; set; } }
}