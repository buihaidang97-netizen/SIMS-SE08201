namespace SIMS.Models;

// Thẻ lớp trong trang Lớp phụ trách.
public sealed record TeacherClassCardDto(
    int ClassId,
    string Code,
    string SubjectCode,
    string SubjectName,
    string? MajorCode,
    int Status,
    string Schedule,
    int ActiveStudents,
    int PastSessions,
    int TotalSessions,
    bool HasSessionToday = false)
{
    public int ProgressPercent => TotalSessions == 0 ? 0 : (int)Math.Round(100.0 * PastSessions / TotalSessions);
}
