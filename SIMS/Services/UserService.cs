using SIMS.Interfaces;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public class UserService : IUserService
{
    private readonly IUserRepository _users;

    public UserService(IUserRepository users)
    {
        _users = users;
    }

    public async Task<User?> LoginAsync(string email, string password)
    {
        var user = await _users.GetByEmailAsync(email);
        if (user == null) return null;
        return BCrypt.Net.BCrypt.Verify(password, user.HashPassword) ? user : null;
    }

    public Task<List<User>> GetAllAsync() => _users.GetAllAsync();

    public Task<User?> GetByIdAsync(int id) => _users.GetByIdAsync(id);

    public async Task CreateAsync(User user, string password)
    {
        if (await _users.EmailExistsAsync(user.Email))
            throw new InvalidOperationException($"Email {user.Email} đã tồn tại.");

        user.HashPassword = BCrypt.Net.BCrypt.HashPassword(password);
        await _users.AddAsync(user);
    }

    public async Task UpdateAsync(User user, string? newPassword)
    {
        if (!string.IsNullOrWhiteSpace(newPassword))
            user.HashPassword = BCrypt.Net.BCrypt.HashPassword(newPassword);
        await _users.UpdateAsync(user);
    }
}
