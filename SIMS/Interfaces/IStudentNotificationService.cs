using SIMS.Models;

namespace SIMS.Interfaces;

public interface IStudentNotificationService
{
    Task<NotificationResult<bool>> MarkAnnouncementReadAsync(int actorUserId, Guid announcementId, CancellationToken cancellationToken = default);
    Task<NotificationResult<NotificationInboxDto>> GetInboxAsync(int actorUserId, bool unreadOnly, int page, CancellationToken cancellationToken = default);
    Task<NotificationResult<NotificationInboxDto>> GetInboxAsync(int actorUserId, string? search, string? status, int page, CancellationToken cancellationToken = default);
    Task<NotificationResult<bool>> MarkReadAsync(int actorUserId, long notificationId, CancellationToken cancellationToken = default);
    Task<NotificationResult<int>> MarkAllReadAsync(int actorUserId, CancellationToken cancellationToken = default);
}
