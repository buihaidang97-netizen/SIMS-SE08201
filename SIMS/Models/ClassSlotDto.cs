namespace SIMS.Models;

// Ca học (hàng của thời khóa biểu).
public sealed record ClassSlotDto(int SlotNumber, string Label, TimeOnly StartTime, TimeOnly EndTime);
