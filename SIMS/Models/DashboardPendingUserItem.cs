namespace SIMS.Models;

public sealed record DashboardPendingUserItem(
    int UserId,
    string FullName,
    string Email,
    string? StudentCode,
    DateTime CreatedAt);

