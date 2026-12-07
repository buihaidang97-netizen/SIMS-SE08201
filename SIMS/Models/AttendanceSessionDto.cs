namespace SIMS.Models;

public sealed record AttendanceSessionDto(int ClassSessionId, int ClassRoomId, DateOnly SessionDate, string? TimeLabel = null,
    int PresentCount = 0, int AbsentCount = 0, int LateCount = 0,
    int? SlotNumber = null, TimeOnly? StartTime = null, TimeOnly? EndTime = null, string? Room = null,
    bool IsOpen = true)
{
    /// <summary>Thời điểm được bắt đầu điểm danh: giờ bắt đầu ca của ngày học; buổi chưa có ca thì 00:00 ngày học.</summary>
    public DateTime OpensAt => SessionDate.ToDateTime(StartTime ?? TimeOnly.MinValue);
}
