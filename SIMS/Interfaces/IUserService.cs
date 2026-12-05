using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface IUserService
{
    Task<List<User>> GetAllAsync();
    Task<User?> GetByIdAsync(int id);
    Task CreateAsync(User user, string password);
    Task UpdateAsync(User user, string? newPassword);
    Task DeleteAsync(int id);
}
