using SIMS.Models;
using SIMS.Patterns.Observer;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface IDeadlineReminderRepository
{
    /// <summary>Mở giao dịch Serializable và khóa chu kỳ; null khi worker khác đang giữ khóa.</summary>
    Task<IDeadlineReminderTransaction?> TryBeginCycleAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<DeadlineReminderSourceDto>> GetSourcesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AssignmentDeadlineReminder>> GetJobsAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<NotificationRecipientCandidateDto>> GetRecipientCandidatesAsync(int classRoomId,
        CancellationToken cancellationToken = default);
    void AddJob(AssignmentDeadlineReminder job);
    void AddNotification(AssignmentNotification notification, DateTimeOffset createdAt);
}
