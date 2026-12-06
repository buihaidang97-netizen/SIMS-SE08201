namespace SIMS.Patterns.Observer;

public sealed record DeadlineReminder(AssignmentNotification Notification, DateTimeOffset NotifyAt);
