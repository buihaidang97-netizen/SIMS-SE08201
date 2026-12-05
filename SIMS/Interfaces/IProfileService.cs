using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface IProfileService
{
    Task<User?> GetByIdAsync(int id);
    Task UpdateAsync(User user, string? newPassword);
    Task<bool> ChangePasswordAsync(int id, string currentPassword, string newPassword);
    bool IsProfileComplete(User user);
}

