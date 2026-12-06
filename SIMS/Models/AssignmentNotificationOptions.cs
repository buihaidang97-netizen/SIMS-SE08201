namespace SIMS.Models;

public sealed class AssignmentNotificationOptions
{
    // Assignment.Deadline là datetime2 không có offset; hợp đồng mặc định là giờ Việt Nam.
    public TimeSpan DeadlineUtcOffset { get; set; } = TimeSpan.FromHours(7);
}
