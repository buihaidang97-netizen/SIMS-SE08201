using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

public class UserRepository : IUserRepository
{
    private readonly SimsDbContext _db;

    public UserRepository(SimsDbContext db)
    {
        _db = db;
    }

    public Task<User?> GetByEmailAsync(string email) =>
        _db.Users.FirstOrDefaultAsync(u => u.Email == email);

    public Task<User?> GetByIdAsync(int id) =>
        _db.Users.FirstOrDefaultAsync(u => u.UserId == id);

    public Task<List<User>> GetAllAsync() =>
        _db.Users.OrderBy(u => u.UserId).ToListAsync();

    public Task<bool> EmailExistsAsync(string email, int? excludeUserId = null) =>
        _db.Users.AnyAsync(u => u.Email == email && (!excludeUserId.HasValue || u.UserId != excludeUserId.Value));

    public Task<bool> StudentCodeExistsAsync(string studentCode, int? excludeUserId = null) =>
        _db.Users.AnyAsync(u => u.StudentCode == studentCode && (!excludeUserId.HasValue || u.UserId != excludeUserId.Value));

    public async Task AddAsync(User user)
    {
        _db.Users.Add(user);
        await _db.SaveChangesAsync();
    }

    public async Task UpdateAsync(User user)
    {
        _db.Users.Update(user);
        await _db.SaveChangesAsync();
    }

    public async Task DeleteAsync(User user)
    {
        _db.Users.Remove(user);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new InvalidOperationException("Không thể xóa tài khoản đã có dữ liệu liên quan. Hãy dùng nút Khóa.");
        }
    }
}
