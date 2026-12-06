namespace SIMS.Models;

public sealed record AssignmentNotificationSourceDto(int AssignmentId, int ClassRoomId, int? TeacherId, string Title, DateTime Deadline);
