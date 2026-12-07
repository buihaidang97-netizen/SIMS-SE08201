using SIMS.Models;
using SIMS.Patterns.Observer;

namespace SIMS.Interfaces;

public interface IStudentNotificationRepository
{
    Task<AssignmentNotification?> FindDeliveryAsync(Guid eventId, AssignmentNotificationKind kind, int studentId, CancellationToken cancellationToken = default);
    Task<NotificationDeliveryContextDto> GetDeliveryContextAsync(int assignmentId, int classRoomId, int studentId, CancellationToken cancellationToken = default);
    Task<AssignmentNotification> InsertOrGetAsync(AssignmentNotification notification, DateTimeOffset createdAt, CancellationToken cancellationToken = default);
    Task<string?> GetUserRoleAsync(int userId, CancellationToken cancellationToken = default);
    Task<NotificationInboxDto> GetInboxAsync(int studentId, string search, string status, int page, int pageSize, CancellationToken cancellationToken = default);
    Task<bool> MarkReadAsync(int studentId, long notificationId, DateTimeOffset readAt, CancellationToken cancellationToken = default);
    Task<int> MarkAllReadAsync(int studentId, DateTimeOffset readAt, CancellationToken cancellationToken = default);
    Task<bool> MarkAnnouncementReadAsync(int studentId, Guid announcementId, DateTimeOffset readAt, CancellationToken cancellationToken = default);
}
