namespace SIMS.Patterns.Observer;

public sealed record AssignmentNotification(
    Guid EventId, int AssignmentId, int ClassRoomId, int StudentId,
    AssignmentNotificationKind Kind, string Title, DateTimeOffset DueAt)
{
    public string IdempotencyKey => FormattableString.Invariant($"{EventId:N}:{Kind}:{StudentId}");
}
