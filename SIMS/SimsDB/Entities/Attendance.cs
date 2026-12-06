namespace SIMS.SimsDB.Entities;

public class Attendance
{
    public int AttendanceId { get; set; }
    public int ClassSessionId { get; set; }
    public int UserId { get; set; }
    public string Status { get; set; } = "P";
    public string? Note { get; set; }
    public DateTime? AttendanceTime { get; set; }
    public bool IsRestored { get; set; }
    public DateTime? RestoredAt { get; set; }
    public int? RestoredBy { get; set; }
    public string? RestoreReason { get; set; }
}
