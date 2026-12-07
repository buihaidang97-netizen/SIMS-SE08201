namespace SIMS.Models;

public sealed record StudentSessionDto(int SessionId, int ClassId, string ClassCode, string Subject,
    string Teacher, DateTime Date, int? SlotNumber, TimeOnly? StartTime, TimeOnly? EndTime,
    string? Room, string? Status, string? Note, bool IsEnrolled)
{
    public DateTime? AttendanceTime { get; init; }
    public DateOnly Day => DateOnly.FromDateTime(Date);
    public string ScheduleLabel => StartTime is { } start && EndTime is { } end
        ? $"{(SlotNumber is { } slot ? $"Ca {slot} · " : "")}{start:HH:mm} – {end:HH:mm}"
        : "Chưa có ca học";
    public string StatusLabel => Status switch { "P" => "Có mặt", "L" => "Đi muộn", "A" => "Vắng mặt", _ => "Chưa điểm danh" };
}
