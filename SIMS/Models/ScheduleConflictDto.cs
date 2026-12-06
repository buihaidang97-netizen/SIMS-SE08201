namespace SIMS.Models;

// Một ô lịch đã bận (trùng phòng hoặc trùng giảng viên) – dùng cho thời khóa biểu và báo trùng khi lưu.
public sealed record ScheduleConflictDto(DateTime Date, int SlotNumber, string ClassCode, string Reason);
