using System.ComponentModel.DataAnnotations;
using SIMS.Models;

namespace SIMS.Preview;

// Dữ liệu giả chỉ phục vụ màn hình xem thử, không đại diện phân công/ghi danh thật.
public static class AttendancePreviewData
{
    public static AttendanceViewModel? Create(int? classRoomId, int? classSessionId)
    {
        var model = new AttendanceViewModel
        {
            IsPreview = true,
            ClassRoomId = classRoomId,
            ClassSessionId = classSessionId,
            Classes = new()
            {
                new() { ClassRoomId = 10, ClassCode = "APDP-SE08201", SubjectName = "Applied Programming and Design Principles" },
                new() { ClassRoomId = 11, ClassCode = "SDLC-SE08201", SubjectName = "Software Development Life Cycles" },
                new() { ClassRoomId = 12, ClassCode = "UIUX-SE08201", SubjectName = "User Interface Design" }
            }
        };

        if (classRoomId == null)
        {
            if (classSessionId != null) return null;
            model.Sessions = model.Classes.SelectMany(item => Create(item.ClassRoomId, null)!.Sessions).ToList();
            return model;
        }
        if (!model.Classes.Any(item => item.ClassRoomId == classRoomId))
            return null;

        model.Sessions = classRoomId switch
        {
            10 => new()
            {
                new() { ClassSessionId = 101, ClassRoomId = 10, SessionDate = new(2026, 12, 4), TimeLabel = "Ca sáng · 08:00–10:00" },
                new() { ClassSessionId = 102, ClassRoomId = 10, SessionDate = new(2026, 12, 2), TimeLabel = "Ca sáng · 08:00–10:00", PresentCount = 1, AbsentCount = 1, LateCount = 1 }
            },
            11 => new()
            {
                new() { ClassSessionId = 201, ClassRoomId = 11, SessionDate = new(2026, 12, 4), TimeLabel = "Ca chiều · 13:00–15:00" }
            },
            _ => new()
        };
        model.Sessions = model.Sessions.OrderBy(session => session.SessionDate)
            .ThenBy(session => session.ClassSessionId).ToList();

        if (classSessionId == null)
            return model;
        if (!model.Sessions.Any(item => item.ClassSessionId == classSessionId))
            return null;

        if (classRoomId == 10)
        {
            model.Students = new()
            {
                new() { StudentId = 21, StudentCode = "BH00021", FullName = "Nguyễn Minh An", Status = classSessionId == 102 ? "P" : null },
                new() { StudentId = 22, StudentCode = "BH00022", FullName = "Trần Thanh Bình", Status = classSessionId == 102 ? "A" : null },
                new() { StudentId = 23, StudentCode = null, FullName = "Lê Hải Châu", Status = classSessionId == 102 ? "L" : null }
            };
        }

        return model;
    }

    /// <summary>Giữ lựa chọn xem thử trên danh sách mẫu đã đối chiếu, không ghi dữ liệu.</summary>
    public static ValidationResult? ApplySubmission(AttendanceViewModel model, AttendanceFormViewModel form)
    {
        var expected = model.Students.ToDictionary(student => student.StudentId);
        if (expected.Count == 0 || form.Students == null || form.Students.Count != expected.Count
            || form.Students.Any(student => student == null || !expected.ContainsKey(student.StudentId))
            || form.Students.Select(student => student.StudentId).Distinct().Count() != expected.Count)
        {
            return new ValidationResult("Danh sách sinh viên không khớp dữ liệu mẫu. Hãy kiểm tra lại danh sách đã nạp.");
        }

        // Giữ thứ tự request để lỗi Students[i].Status luôn trỏ đúng sinh viên.
        model.Students = form.Students.Select(student => new AttendanceStudentViewModel
        {
            StudentId = student.StudentId,
            StudentCode = expected[student.StudentId].StudentCode,
            FullName = expected[student.StudentId].FullName,
            Status = student.Status,
            Note = student.Note
        }).ToList();
        return null;
    }
}
