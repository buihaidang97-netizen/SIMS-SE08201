namespace SIMS.Models;

public sealed record DeadlineReminderCycleResult(int ScheduledJobs = 0, int SentJobs = 0,
    int Notifications = 0, int CancelledJobs = 0, int SkippedJobs = 0, bool LockBusy = false);
