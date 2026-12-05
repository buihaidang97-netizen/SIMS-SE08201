using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface IAuthUserService
{
    Task<User?> LoginAsync(string email, string password);
    Task<bool> EmailExistsAsync(string email);
    Task<User?> GetByEmailAsync(string email);
    Task CreateAsync(User user, string password);
    Task UpdateAsync(User user, string? newPassword);
    Task<User> ProvisionExternalAsync(string email, string fullName);
    bool IsProfileComplete(User user);
}

