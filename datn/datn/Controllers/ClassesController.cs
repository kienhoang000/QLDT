using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using System.Text;
using System.Text.RegularExpressions;
using datn.Data;
using datn.Models;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System;

namespace datn.Controllers
{
    [Authorize(Roles = "Admin")] 
    public class ClassesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ClassesController(ApplicationDbContext context)
        {
            _context = context;
        }

        //chuyển đổi không dấu
        private string ConvertToUnSign(string input)
        {
            if (string.IsNullOrEmpty(input)) return input;
            Regex regex = new Regex("\\p{IsCombiningDiacriticalMarks}+");
            string temp = input.Normalize(System.Text.NormalizationForm.FormD);
            return regex.Replace(temp, String.Empty).Replace('\u0111', 'd').Replace('\u0110', 'D').ToLower();
        }
        // 1. TRANG CHỦ: DANH SÁCH LỚP HỌC 
        public async Task<IActionResult> Index(string searchStr, int? page)
        {
            var rawClasses = await _context.Class.ToListAsync();

            if (!string.IsNullOrEmpty(searchStr))
            {
                string searchUnsign = ConvertToUnSign(searchStr.Trim());
                rawClasses = rawClasses.Where(c => ConvertToUnSign(c.ClassName).Contains(searchUnsign)).ToList();
                ViewBag.CurrentSearch = searchStr;
            }

            int pageSize = 10;
            int pageNumber = page ?? 1;
            int totalItems = rawClasses.Count;
            int totalPages = (int)Math.Ceiling((double)totalItems / pageSize);

            var pagedClasses = rawClasses.Skip((pageNumber - 1) * pageSize).Take(pageSize).ToList();

            ViewBag.CurrentPage = pageNumber;
            ViewBag.TotalPages = totalPages;
            ViewBag.TotalItems = totalItems;

            var teachers = await _context.Accounts.Where(a => a.RoleId == 2).ToListAsync(); // RoleId = 2 là Giáo viên
            var subjects = await _context.Subjects.ToListAsync();

            ViewBag.Teachers = new SelectList(teachers, "AccountId", "FullName");
            ViewBag.Subjects = new SelectList(subjects, "SubjectId", "SubjectName");
            ViewBag.Classes = new SelectList(await _context.Class.ToListAsync(), "ClassId", "ClassName");

            var assignments = await _context.TeacherClass
                .Include(tc => tc.Teacher).Include(tc => tc.Class).Include(tc => tc.Subject).ToListAsync();
            ViewBag.Assignments = assignments;

            var studentCounts = await _context.StudentClass
                .GroupBy(sc => sc.ClassId)
                .Select(g => new { ClassId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.ClassId, x => x.Count);

            ViewBag.StudentCounts = studentCounts;

            return View(pagedClasses);
        }

        // 2. TẠO LỚP HỌC PHẦN MỚI
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateClass(string className, string academicYear)
        {
            if (!string.IsNullOrWhiteSpace(className) && !string.IsNullOrWhiteSpace(academicYear))
            {
                string trimmedName = className.Trim();
                string trimmedYear = academicYear.Trim();

                bool isDuplicate = await _context.Class
                    .AnyAsync(c => EF.Functions.Collate(c.ClassName, "SQL_Latin1_General_CP1_CI_AI") == EF.Functions.Collate(trimmedName, "SQL_Latin1_General_CP1_CI_AI")
                                && c.AcademicYear == trimmedYear);

                if (isDuplicate)
                {
                    TempData["ErrorMessage"] = $"Lỗi: Lớp '{trimmedName}' trong năm học '{trimmedYear}' đã tồn tại!";
                    return RedirectToAction(nameof(Index));
                }

                var newClass = new Class { ClassName = trimmedName, AcademicYear = trimmedYear };
                _context.Class.Add(newClass);
                await _context.SaveChangesAsync();

                TempData["SuccessMessage"] = $"Khởi tạo lớp '{trimmedName}' ({trimmedYear}) thành công!";
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditClass(int classId, string newClassName, string newAcademicYear)
        {
            if (string.IsNullOrWhiteSpace(newClassName) || string.IsNullOrWhiteSpace(newAcademicYear))
            {
                TempData["ErrorMessage"] = "Lỗi: Thông tin cập nhật không được để trống!";
                return RedirectToAction(nameof(Index));
            }

            string trimmedName = newClassName.Trim();
            string trimmedYear = newAcademicYear.Trim();

            var cls = await _context.Class.FindAsync(classId);
            if (cls == null)
            {
                TempData["ErrorMessage"] = "Lỗi: Không tìm thấy lớp học phần!";
                return RedirectToAction(nameof(Index));
            }

            if (cls.ClassName.Equals(trimmedName, StringComparison.OrdinalIgnoreCase) && cls.AcademicYear == trimmedYear)
            {
                return RedirectToAction(nameof(Index));
            }
            //kiểm tra trùng lặp
            bool isDuplicate = await _context.Class
                .AnyAsync(c => c.ClassId != classId &&
                               EF.Functions.Collate(c.ClassName, "SQL_Latin1_General_CP1_CI_AI") == EF.Functions.Collate(trimmedName, "SQL_Latin1_General_CP1_CI_AI") &&
                               c.AcademicYear == trimmedYear);

            if (isDuplicate)
            {
                TempData["ErrorMessage"] = $"Lỗi: Tên lớp '{trimmedName}' trong năm học '{trimmedYear}' đã tồn tại!";
                return RedirectToAction(nameof(Index));
            }

            cls.ClassName = trimmedName;
            cls.AcademicYear = trimmedYear;
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Cập nhật lớp thành công!";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> DeleteClass(int id)
        {
            var cls = await _context.Class.FindAsync(id);
            if (cls != null)
            {
                _context.Class.Remove(cls);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Đã xóa lớp học thành công!" });
            }
            return Json(new { success = false, message = "Không tìm thấy dữ liệu lớp học!" });
        }
        // 3. LẤY DANH SÁCH SINH VIÊN 
        [HttpGet]
        public async Task<IActionResult> GetStudentsByClass(int id, string searchStr = "")
        {
            var targetClass = await _context.Class.FindAsync(id);
            if (targetClass == null) return Json(new { inClass = new List<object>(), noClass = new List<object>() });

            var currentSubject = await _context.TeacherClass
                .Where(tc => tc.ClassId == id)
                .Select(tc => tc.SubjectId)
                .FirstOrDefaultAsync();

            // 1. Danh sách ĐÃ TRONG LỚP
            var inClass = await _context.StudentClass
                .Where(sc => sc.ClassId == id)
                .Include(sc => sc.Student)
                .Select(sc => new { accountId = sc.StudentId, fullName = sc.Student!.FullName, username = sc.Student.Username })
                .ToListAsync();

            // 2. Danh sách CHƯA CÓ LỚP 
            var studentIdsAlreadyStudyingThisSubjectInSameYear = await _context.StudentClass
                .Include(sc => sc.Class)
                .Where(sc => sc.Class!.AcademicYear == targetClass.AcademicYear &&
                             _context.TeacherClass.Any(tc => tc.ClassId == sc.ClassId && tc.SubjectId == currentSubject))
                .Select(sc => sc.StudentId)
                .ToListAsync();

            var noClassQuery = _context.Accounts
                .Where(a => a.RoleId == 3 && !studentIdsAlreadyStudyingThisSubjectInSameYear.Contains(a.AccountId));

            if (!string.IsNullOrEmpty(searchStr))
            {
                searchStr = searchStr.ToLower();
                noClassQuery = noClassQuery.Where(a => a.FullName.ToLower().Contains(searchStr) || a.Username.ToLower().Contains(searchStr));
            }

            var noClass = await noClassQuery
                .Select(a => new { accountId = a.AccountId, fullName = a.FullName, username = a.Username })
                .Take(50)
                .ToListAsync();

            return Json(new { inClass, noClass });
        }

        // 4. XỬ LÝ ĐĂNG KÝ XẾP LỚP (KIỂM TRA NĂM HỌC)
        [HttpPost]
        public async Task<IActionResult> AssignStudentsToClass(int classId, List<int> studentIds)
        {
            if (studentIds == null || studentIds.Count == 0)
                return Json(new { success = false, message = "Vui lòng chọn ít nhất một sinh viên!" });

            var targetClass = await _context.Class.FindAsync(classId);
            var currentSubjectId = await _context.TeacherClass
                .Where(tc => tc.ClassId == classId)
                .Select(tc => tc.SubjectId)
                .FirstOrDefaultAsync();

            if (currentSubjectId == 0)
                return Json(new { success = false, message = "Lớp này chưa được phân công môn học (Tab 3)!" });

            try
            {
                foreach (var studentId in studentIds)
                {
                    // Chặn trùng lặp trong CÙNG 1 NĂM HỌC
                    var conflictingClass = await _context.StudentClass
                        .Include(sc => sc.Class)
                        .Where(sc => sc.StudentId == studentId &&
                                     _context.TeacherClass.Any(tc => tc.ClassId == sc.ClassId && tc.SubjectId == currentSubjectId))
                        .Select(sc => sc.Class)
                        .FirstOrDefaultAsync();

                    if (conflictingClass != null && conflictingClass.AcademicYear == targetClass!.AcademicYear)
                    {
                        var studentName = await _context.Accounts.Where(a => a.AccountId == studentId).Select(a => a.FullName).FirstOrDefaultAsync();
                        return Json(new { success = false, message = $"Sinh viên '{studentName}' đã học môn này ở lớp '{conflictingClass.ClassName}' trong cùng năm học '{targetClass.AcademicYear}'!" });
                    }

                    var exists = await _context.StudentClass.AnyAsync(sc => sc.StudentId == studentId && sc.ClassId == classId);
                    if (!exists)
                    {
                        _context.StudentClass.Add(new StudentClass { StudentId = studentId, ClassId = classId });
                    }
                }

                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Xếp lớp học phần cho sinh viên thành công!" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = "Lỗi hệ thống phát sinh: " + (ex.InnerException?.Message ?? ex.Message) });
            }
        }

        [HttpPost]
        public async Task<IActionResult> RemoveStudentFromClass(int studentId, int classId)
        {
            var studentClassReg = await _context.StudentClass.FirstOrDefaultAsync(sc => sc.StudentId == studentId && sc.ClassId == classId);
            if (studentClassReg != null)
            {
                _context.StudentClass.Remove(studentClassReg);
                await _context.SaveChangesAsync();
                return Json(new { success = true });
            }
            return Json(new { success = false });
        }

        // 6. PHÂN CÔNG GIẢNG DẠY
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignTeacher(int teacherId, int classId, int subjectId)
        {
            var existingAssignment = await _context.TeacherClass
                .Include(tc => tc.Teacher)
                .FirstOrDefaultAsync(tc => tc.ClassId == classId);

            if (existingAssignment != null)
            {
                TempData["ErrorMessage"] = $"Lỗi: Lớp học phần này đã được giao cho Giảng viên '{existingAssignment.Teacher?.FullName}'. Mỗi lớp chỉ 1 GV phụ trách!";
                return RedirectToAction(nameof(Index));
            }

            var assignment = new TeacherClass { TeacherId = teacherId, ClassId = classId, SubjectId = subjectId };
            _context.TeacherClass.Add(assignment);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Thiết lập phân công giảng dạy thành công!";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> DeleteAssignment(int id)
        {
            var assignment = await _context.TeacherClass.FindAsync(id);
            if (assignment != null)
            {
                _context.TeacherClass.Remove(assignment);
                await _context.SaveChangesAsync();
                return Json(new { success = true });
            }
            return Json(new { success = false });
        }

        // 7.TAB 4: TRA CỨU
        [HttpGet]
        public async Task<IActionResult> GetStudentListForTab4(int classId, string searchString = "")
        {
            var query = _context.StudentClass.Include(sc => sc.Student).Where(sc => sc.ClassId == classId).AsQueryable();

            if (!string.IsNullOrEmpty(searchString))
            {
                searchString = searchString.ToLower();
                query = query.Where(sc => sc.Student!.FullName.ToLower().Contains(searchString) || sc.Student.Username.ToLower().Contains(searchString));
            }

            var students = await query.Select(sc => new {
                sc.StudentId,
                Username = sc.Student!.Username,
                FullName = sc.Student.FullName,
                Email = sc.Student.Email
            }).ToListAsync();

            return Json(students);
        }

        [HttpPost]
        public async Task<IActionResult> RemoveStudentForTab4(int classId, int studentId)
        {
            var studentClass = await _context.StudentClass.FirstOrDefaultAsync(sc => sc.ClassId == classId && sc.StudentId == studentId);
            if (studentClass != null)
            {
                _context.StudentClass.Remove(studentClass);
                await _context.SaveChangesAsync();
                return Json(new { success = true, message = "Đã đưa sinh viên ra khỏi lớp!" });
            }
            return Json(new { success = false, message = "Không tìm thấy dữ liệu." });
        }

        // 8. TÍNH NĂNG IMPORT BẰNG EXCEL 
        [HttpPost]
        public async Task<IActionResult> ImportStudentsFromFile(int classId, IFormFile uploadFile)
        {
            if (uploadFile == null || uploadFile.Length == 0 || !uploadFile.FileName.EndsWith(".xlsx"))
                return Json(new { success = false, message = "Vui lòng chọn file Excel (.xlsx) hợp lệ!" });

            var targetClass = await _context.Class.FindAsync(classId);
            var currentSubjectId = await _context.TeacherClass
                .Where(tc => tc.ClassId == classId)
                .Select(tc => tc.SubjectId)
                .FirstOrDefaultAsync();

            if (currentSubjectId == 0)
                return Json(new { success = false, message = "Lớp này chưa được phân công môn học (Tab 3)!" });

            var studentUsernames = new List<string>();

            try
            {
                using (var workbook = new XLWorkbook(uploadFile.OpenReadStream()))
                {
                    var worksheet = workbook.Worksheet(1);
                    var rows = worksheet.RowsUsed().Skip(1);

                    foreach (var row in rows)
                    {
                        var username = row.Cell(1).Value.ToString().Trim();
                        if (!string.IsNullOrWhiteSpace(username)) studentUsernames.Add(username);
                    }
                }
            }
            catch (Exception)
            {
                return Json(new { success = false, message = "Không thể đọc file Excel. Định dạng không hợp lệ!" });
            }

            if (!studentUsernames.Any()) return Json(new { success = false, message = "File Excel trống!" });

            var validStudents = await _context.Accounts
                .Where(a => a.RoleId == 3 && studentUsernames.Contains(a.Username))
                .ToListAsync();

            if (!validStudents.Any()) return Json(new { success = false, message = "Hệ thống không tìm thấy mã sinh viên nào khớp!" });

            int successCount = 0;
            int duplicateCount = 0;
            int conflictCount = 0;

            foreach (var student in validStudents)
            {
                // Chặn trùng lặp trong CÙNG 1 NĂM HỌC
                var conflictingClass = await _context.StudentClass
                    .Include(sc => sc.Class)
                    .Where(sc => sc.StudentId == student.AccountId &&
                                 _context.TeacherClass.Any(tc => tc.ClassId == sc.ClassId && tc.SubjectId == currentSubjectId))
                    .Select(sc => sc.Class)
                    .FirstOrDefaultAsync();

                if (conflictingClass != null && conflictingClass.AcademicYear == targetClass!.AcademicYear)
                {
                    conflictCount++;
                    continue;
                }

                var isExist = await _context.StudentClass.AnyAsync(sc => sc.StudentId == student.AccountId && sc.ClassId == classId);
                if (!isExist)
                {
                    _context.StudentClass.Add(new StudentClass { StudentId = student.AccountId, ClassId = classId });
                    successCount++;
                }
                else { duplicateCount++; }
            }

            await _context.SaveChangesAsync();

            string resultMessage = $"Đã Import thành công {successCount} sinh viên vào lớp.";
            if (conflictCount > 0) resultMessage += $" Bỏ qua {conflictCount} sinh viên do đã học lớp khác cùng Năm Học.";
            if (duplicateCount > 0) resultMessage += $" Bỏ qua {duplicateCount} sinh viên đã có sẵn trong lớp.";

            return Json(new { success = true, message = resultMessage });
        }

       
        // 9. GỠ SINH VIÊN HÀNG LOẠT BẰNG EXCEL
       
        [HttpPost]
        public async Task<IActionResult> RemoveStudentsFromFile(int classId, IFormFile uploadFile)
        {
            if (uploadFile == null || uploadFile.Length == 0 || !uploadFile.FileName.EndsWith(".xlsx"))
                return Json(new { success = false, message = "Vui lòng chọn file Excel (.xlsx) hợp lệ!" });

            var studentUsernames = new List<string>();

            try
            {
                using (var workbook = new XLWorkbook(uploadFile.OpenReadStream()))
                {
                    var worksheet = workbook.Worksheet(1);
                    var rows = worksheet.RowsUsed().Skip(1);

                    foreach (var row in rows)
                    {
                        var username = row.Cell(1).Value.ToString().Trim();
                        if (!string.IsNullOrWhiteSpace(username)) studentUsernames.Add(username);
                    }
                }
            }
            catch (Exception)
            {
                return Json(new { success = false, message = "Không thể đọc file Excel. Định dạng không hợp lệ!" });
            }

            if (!studentUsernames.Any()) return Json(new { success = false, message = "File Excel trống!" });

            var validStudentIds = await _context.Accounts
                .Where(a => a.RoleId == 3 && studentUsernames.Contains(a.Username))
                .Select(a => a.AccountId)
                .ToListAsync();

            if (!validStudentIds.Any()) return Json(new { success = false, message = "Không tìm thấy sinh viên nào khớp với file Excel!" });

            var recordsToRemove = await _context.StudentClass
                .Where(sc => sc.ClassId == classId && validStudentIds.Contains(sc.StudentId))
                .ToListAsync();

            int removedCount = recordsToRemove.Count;

            if (removedCount > 0)
            {
                _context.StudentClass.RemoveRange(recordsToRemove);
                await _context.SaveChangesAsync();
            }

            string resultMessage = $"Đã gỡ thành công {removedCount} sinh viên khỏi lớp.";
            int notFoundCount = studentUsernames.Count - removedCount;
            if (notFoundCount > 0) resultMessage += $" (Bỏ qua {notFoundCount} mã không nằm trong lớp này).";

            return Json(new { success = true, message = resultMessage });
        }
    }
}