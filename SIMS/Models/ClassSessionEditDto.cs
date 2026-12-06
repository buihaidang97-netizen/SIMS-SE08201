namespace SIMS.Models;

// Buổi học cần đổi lịch, kèm thông tin lớp để hiển thị và kiểm tra khóa.
public sealed record ClassSessionEditDto(
    int SessionId,
    int ClassId,
    string ClassCode,
    int Number,
    DateTime Date,
    int? SlotNumber,
    int? RoomId,
    string? RoomName,
    int ClassStatus,
    bool HasAttendance);
