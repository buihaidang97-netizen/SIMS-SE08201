namespace SIMS.Models;

public sealed record NotificationInboxDto(IReadOnlyList<StudentNotificationDto> Items, int TotalCount,
    int UnreadCount, int FilteredCount, bool UnreadOnly, int Page, int PageSize)
{
    public int TotalPages => Math.Max(1, (int)Math.Ceiling((double)FilteredCount / PageSize));
}
