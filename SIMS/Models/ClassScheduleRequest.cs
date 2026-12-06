namespace SIMS.Models;

// Dữ liệu lịch khi mở lớp: server tự sinh buổi từ đây, không nhận danh sách ngày từ trình duyệt.
public sealed record ClassScheduleRequest(DateTime StartDate, int TotalSessions, int RoomId, IReadOnlyList<SchedulePick> Picks);
