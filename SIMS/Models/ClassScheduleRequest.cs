namespace SIMS.Models;

// Dữ liệu lịch khi mở lớp: server tự sinh buổi từ đây, không nhận danh sách ngày từ trình duyệt.
// AllowConflicts = người dùng đã xác nhận vẫn tạo lớp dù có buổi trùng phòng/GV.
public sealed record ClassScheduleRequest(DateTime StartDate, int TotalSessions, int RoomId, IReadOnlyList<SchedulePick> Picks, bool AllowConflicts = false);
