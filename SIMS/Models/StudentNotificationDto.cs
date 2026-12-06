using SIMS.Patterns.Observer;

namespace SIMS.Models;

public sealed record StudentNotificationDto(long NotificationId, string Title, string ClassCode,
    AssignmentNotificationKind Kind, DateTimeOffset? DueAt, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt,
    string? Body = null, string? SenderName = null, Guid? AnnouncementId = null);
