using SIMS.Patterns.Observer;

namespace SIMS.SimsDB.Entities;

public class StudentNotification
{
    public long NotificationId { get; set; }
    public Guid EventId { get; set; }
    public int AssignmentId { get; set; }
    public int ClassRoomId { get; set; }
    public int StudentId { get; set; }
    public AssignmentNotificationKind Kind { get; set; }
    public string Title { get; set; } = "";
    public DateTimeOffset DueAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}
