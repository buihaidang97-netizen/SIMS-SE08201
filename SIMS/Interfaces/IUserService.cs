using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface IUserService
{
    Task<List<User>> GetAllAsync();
    Task<List<User>> SearchAsync(string? query, string? role, string? status, int? majorId, IReadOnlyCollection<string>? allowedStatuses = null);
    Task<int> CountByStatusAsync(string status);
    Task<int> PurgeExpiredRejectedAsync(int retentionDays = 7);
    Task<User?> GetByIdAsync(int id);
    Task CreateAsync(User user, string password);
    Task UpdateAsync(User user, string? newPassword);
    Task DeleteAsync(int id);
    Task<bool> ToggleStatusAsync(int id);
    Task<bool> SetStatusAsync(int id, string status);
}
