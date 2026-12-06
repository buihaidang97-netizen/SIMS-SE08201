namespace SIMS.Models;

public sealed record DashboardNotificationItem(
    string Title,
    DateTimeOffset DueAt,
    bool IsRead);

