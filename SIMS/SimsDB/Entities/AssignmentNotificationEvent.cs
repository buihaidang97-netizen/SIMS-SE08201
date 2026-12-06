namespace SIMS.SimsDB.Entities;

public class AssignmentNotificationEvent
{
    public Guid EventId { get; set; }
    public int AssignmentId { get; set; }
    public int ClassRoomId { get; set; }
    public string Title { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset DueAt { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }
}
