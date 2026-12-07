namespace SIMS.Models;

public class AttendanceSessionViewModel
{
    public int ClassSessionId { get; set; }
    public int ClassRoomId { get; set; }
    public DateOnly SessionDate { get; set; }
    public string? TimeLabel { get; set; }
    public int? SlotNumber { get; set; }
    public TimeOnly? StartTime { get; set; }
    public TimeOnly? EndTime { get; set; }
    public string? Room { get; set; }
    /// <summary>Đã tới giờ bắt đầu ca (do AttendanceService tính); false thì phiếu chỉ xem, ẩn nút Lưu.</summary>
    public bool IsOpen { get; set; } = true;
    public DateTime OpensAt => SessionDate.ToDateTime(StartTime ?? TimeOnly.MinValue);
    public string ScheduleLabel => StartTime is { } start && EndTime is { } end
        ? $"Ca {SlotNumber} · {start:HH:mm} – {end:HH:mm}" : "Chưa có ca học";
    public string WindowLabel
    {
        get
        {
            var now = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(7)).DateTime;
            if (StartTime is not { } start || EndTime is not { } end) return "Chưa có giờ học";
            var day = SessionDate.ToDateTime(TimeOnly.MinValue);
            return now < day.Add(start.ToTimeSpan()) ? "Sắp diễn ra" : now <= day.Add(end.ToTimeSpan()) ? "Đang diễn ra" : "Đã kết thúc";
        }
    }
    public int PresentCount { get; set; }
    public int AbsentCount { get; set; }
    public int LateCount { get; set; }
    public bool HasAttendance => PresentCount + AbsentCount + LateCount > 0;
}
