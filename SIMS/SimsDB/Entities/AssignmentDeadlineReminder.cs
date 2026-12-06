using SIMS.Patterns.Observer;

namespace SIMS.SimsDB.Entities;

// Không FK đến nguồn: giữ lịch sử và có thể hủy lịch nếu module nguồn bị xóa.
public sealed class AssignmentDeadlineReminder
{
    public Guid ReminderId { get; set; }
    public Guid SourceEventId { get; set; }
    public int AssignmentId { get; set; }
    public int ClassRoomId { get; set; }
    public AssignmentNotificationKind Kind { get; set; }
    public DateTimeOffset DueAt { get; set; }
    public DateTimeOffset NotifyAt { get; set; }
    public string Status { get; set; } = "Pending";
    public DateTimeOffset? CompletedAt { get; set; }
}
