namespace SIMS.Models;

/// <summary>
/// Trang chi tiết lớp phụ trách: thống kê, sinh viên + tổng chuyên cần, các buổi học và phiếu điểm danh buổi đang chọn.
/// AttendanceRate = (Có mặt + Muộn) / tổng lượt đã điểm danh; null khi chưa có lượt nào.
/// </summary>
public sealed record TeacherClassDetailViewModel(
    int ClassId,
    string Code,
    string SubjectCode,
    string SubjectName,
    string? MajorCode,
    string? MajorName,
    int Status,
    string Schedule,
    int PastSessions,
    double? AttendanceRate,
    IReadOnlyList<TeacherClassStudentDto> Students,
    IReadOnlyList<TeacherClassSessionDto> Sessions,
    TeacherAttendanceSheetDto? Sheet)
{
    public int TotalSessions => Sessions.Count;

    /// <summary>Buổi được cuộn tới trong danh sách: buổi hôm nay, không có thì buổi sắp tới đầu tiên.</summary>
    public int? FocusSessionId =>
        (Sessions.FirstOrDefault(s => s.State == TeacherSessionState.Today)
         ?? Sessions.FirstOrDefault(s => s.State == TeacherSessionState.Upcoming))?.SessionId;
}
