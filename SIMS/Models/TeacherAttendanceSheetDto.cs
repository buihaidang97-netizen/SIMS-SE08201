namespace SIMS.Models;

/// <summary>Phiếu điểm danh của buổi đang chọn (lấy từ IAttendanceService của Ngọc). CanEdit = false với buổi sắp tới.</summary>
public sealed record TeacherAttendanceSheetDto(
    TeacherClassSessionDto Session,
    bool CanEdit,
    IReadOnlyList<AttendanceStudentDto> Students);
