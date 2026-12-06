namespace SIMS.Models;

public sealed class DeadlineReminderOptions
{
    public TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(30);
    public int MaxDeliveriesPerCycle { get; set; } = 100;
}
