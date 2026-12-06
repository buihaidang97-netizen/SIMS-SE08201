using SIMS.Models;

namespace SIMS.Interfaces;

public interface IAssignmentNotificationRepository
{
    bool HasPendingUnitOfWork { get; }
    Task<INotificationEventTransaction> BeginPreparationAsync(CancellationToken cancellationToken = default);
    Task<string?> GetUserRoleAsync(int userId, CancellationToken cancellationToken = default);
    Task<AssignmentNotificationSourceDto?> GetAssignmentAsync(int assignmentId, CancellationToken cancellationToken = default);
    Task<AssignmentNotificationEventDto?> GetEventAsync(int assignmentId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<NotificationRecipientCandidateDto>> GetRecipientCandidatesAsync(int classRoomId, CancellationToken cancellationToken = default);
    Task AddEventAsync(AssignmentNotificationEventDto snapshot, CancellationToken cancellationToken = default);
    Task MarkPublishedAsync(Guid eventId, DateTimeOffset publishedAt, CancellationToken cancellationToken = default);
}
