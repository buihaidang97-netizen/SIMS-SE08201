namespace SIMS.Models;

public sealed record DeadlineReminderSourceDto(Guid EventId, DateTimeOffset CreatedAt, int OriginalClassRoomId,
    int AssignmentId, int ClassRoomId, string Title, DateTime Deadline);
