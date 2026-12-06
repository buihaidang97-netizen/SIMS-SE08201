using SIMS.Models;

namespace SIMS.Interfaces;

public interface IDeadlineReminderService
{
    Task<DeadlineReminderCycleResult> RunOnceAsync(CancellationToken cancellationToken = default);
}
