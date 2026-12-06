using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface IAuthUserService
{
    Task<User?> LoginAsync(string email, string password);
    Task<bool> EmailExistsAsync(string email);
    Task<bool> StudentCodeExistsAsync(string studentCode, int? excludeUserId = null);
    Task<User?> GetByEmailAsync(string email);
    Task CreateAsync(User user, string password);
    Task CreateWithHashAsync(User user, string passwordHash);
    Task UpdateAsync(User user, string? newPassword);
    Task<User> ProvisionExternalAsync(string email, string fullName);
    bool IsProfileComplete(User user);
}

