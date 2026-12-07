namespace SIMS.Models;

public class DashboardViewModel
{
    public string Role { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public List<DashboardKpiItem> Kpis { get; set; } = new();
    public List<DashboardChartData> Charts { get; set; } = new();
    public List<DashboardPendingUserItem> PendingUsers { get; set; } = new();
    public List<DashboardSessionItem> UpcomingSessions { get; set; } = new();
    public List<DashboardAssignmentItem> UpcomingAssignments { get; set; } = new();
    public List<DashboardNotificationItem> RecentNotifications { get; set; } = new();
}

