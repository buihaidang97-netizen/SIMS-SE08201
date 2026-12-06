namespace SIMS.Models;

// Một buổi học trong trang chi tiết lớp.
public sealed record ClassSessionDto(
    int SessionId,
    int Number,
    DateTime Date,
    int? SlotNumber,
    TimeOnly? StartTime,
    TimeOnly? EndTime,
    string? RoomName,
    bool HasAttendance);
