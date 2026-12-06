using SIMS.Models;

namespace SIMS.Interfaces;

public interface IDashboardService
{
    Task<DashboardViewModel> GetDashboardAsync(int userId, string role, string displayName);
}

