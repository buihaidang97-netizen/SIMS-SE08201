namespace SIMS.Models;

// Một buổi học trong khối "Buổi học & Điểm danh" kèm số lượt Có mặt / Muộn / Vắng đã lưu.
public sealed record TeacherClassSessionDto(
    int SessionId,
    int Number,
    DateTime Date,
    int? SlotNumber,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    string? Room,
    int Present,
    int Late,
    int Absent,
    TeacherSessionState State = TeacherSessionState.Past)
{
    public bool HasAttendance => Present + Late + Absent > 0;
}
