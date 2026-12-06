namespace SIMS.Models;

public sealed record AttendanceSessionDto(int ClassSessionId, int ClassRoomId, DateOnly SessionDate, string? TimeLabel = null,
    int PresentCount = 0, int AbsentCount = 0, int LateCount = 0,
    int? SlotNumber = null, TimeOnly? StartTime = null, TimeOnly? EndTime = null, string? Room = null);
