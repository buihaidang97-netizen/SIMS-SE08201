namespace SIMS.Models;

public sealed record AssignmentNotificationEventDto(Guid EventId, int AssignmentId, int ClassRoomId,
    string Title, DateTimeOffset CreatedAt, DateTimeOffset DueAt, IReadOnlyList<int> StudentIds, DateTimeOffset? PublishedAt = null);
