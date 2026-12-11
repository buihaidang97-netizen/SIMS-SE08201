using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

/// <summary>Adapter Pattern: dịch các lời gọi nghiệp vụ từ UserService sang truy vấn LINQ của EF Core trên SimsDbContext.</summary>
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

    /// <summary>Tìm kiếm người dùng theo tên/email/MSSV và lọc theo vai trò, trạng thái, chuyên ngành (có giới hạn tập trạng thái cho phép).</summary>
    public Task<List<User>> SearchAsync(
        string? query,
        string? role,
        string? status,
        int? majorId,
        IReadOnlyCollection<string>? allowedStatuses = null)
    {
        var q = _db.Users.AsNoTracking().AsQueryable();

        if (allowedStatuses != null && allowedStatuses.Count > 0)
            q = q.Where(u => allowedStatuses.Contains(u.Status));

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            q = q.Where(u =>
                u.FullName.Contains(term)
                || u.Email.Contains(term)
                || (u.StudentCode != null && u.StudentCode.Contains(term)));
        }

        if (!string.IsNullOrWhiteSpace(role))
            q = q.Where(u => u.Role == role);

        if (!string.IsNullOrWhiteSpace(status))
            q = q.Where(u => u.Status == status);

        if (majorId.HasValue)
            q = q.Where(u => u.MajorId == majorId.Value);

        return q.OrderBy(u => u.UserId).ToListAsync();
    }

    public Task<int> CountByStatusAsync(string status) =>
        _db.Users.AsNoTracking().CountAsync(u => u.Status == status);

    /// <summary>Xóa các đơn Pending/Rejected quá mốc cutoff (tuyệt đối không chạm tài khoản Active/Inactive).</summary>
    public async Task<int> DeleteExpiredRejectedAsync(DateTime cutoff)
    {
        var expired = await _db.Users
            .Where(u => UserStatuses.RegistrationQueue.Contains(u.Status) && (u.UpdatedAt ?? u.CreatedAt) <= cutoff)
            .ToListAsync();
        if (expired.Count == 0) return 0;

        var removed = 0;
        foreach (var user in expired)
        {
            _db.Users.Remove(user);
            try
            {
                await _db.SaveChangesAsync();
                removed++;
            }
            catch (DbUpdateException)
            {
                _db.Entry(user).State = EntityState.Unchanged;
            }
        }
        return removed;
    }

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
