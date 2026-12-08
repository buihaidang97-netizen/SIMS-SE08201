using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface IUserRepository
{
    Task<User?> GetByEmailAsync(string email);
    Task<User?> GetByIdAsync(int id);
    Task<List<User>> GetAllAsync();
    Task<List<User>> SearchAsync(string? query, string? role, string? status, int? majorId, IReadOnlyCollection<string>? allowedStatuses = null);
    Task<int> CountByStatusAsync(string status);
    Task<int> DeleteExpiredRejectedAsync(DateTime cutoff);
    Task<bool> EmailExistsAsync(string email, int? excludeUserId = null);
    Task<bool> StudentCodeExistsAsync(string studentCode, int? excludeUserId = null);
    Task AddAsync(User user);
    Task UpdateAsync(User user);
    Task DeleteAsync(User user);
}
