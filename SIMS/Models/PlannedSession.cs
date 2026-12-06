namespace SIMS.Models;

// Một buổi học được sinh ra từ các ô đã chọn, trước khi lưu vào DB.
public sealed record PlannedSession(DateTime Date, int SlotNumber);
