namespace SIMS.Models;

// Dữ liệu đổi lịch một buổi học.
public sealed record RescheduleRequest(int SessionId, DateTime NewDate, int SlotNumber, int RoomId, string Reason);
