using SIMS.Interfaces;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public class UserService : IUserService, IAuthUserService, IProfileService
{
    private readonly IUserRepository _users;

    public UserService(IUserRepository users)
    {
        _users = users;
    }

    /// <summary>Xác thực email và mật khẩu bằng BCrypt; trả về null nếu sai.</summary>
    public async Task<User?> LoginAsync(string email, string password)
    {
        var user = await _users.GetByEmailAsync(email);
        if (user == null) return null;
        return BCrypt.Net.BCrypt.Verify(password, user.HashPassword) ? user : null;
    }

    public Task<bool> EmailExistsAsync(string email) => _users.EmailExistsAsync(email);

    public Task<User?> GetByEmailAsync(string email) => _users.GetByEmailAsync(email);

    public Task<List<User>> GetAllAsync() => _users.GetAllAsync();

    public Task<User?> GetByIdAsync(int id) => _users.GetByIdAsync(id);

    /// <summary>Tạo người dùng mới; chặn trùng email và băm mật khẩu bằng BCrypt.</summary>
    public async Task CreateAsync(User user, string password)
    {
        if (await _users.EmailExistsAsync(user.Email))
            throw new InvalidOperationException($"Email {user.Email} đã tồn tại.");

        user.HashPassword = BCrypt.Net.BCrypt.HashPassword(password);
        await _users.AddAsync(user);
    }

    /// <summary>Cập nhật thông tin người dùng; chỉ băm lại mật khẩu khi có truyền mật khẩu mới.</summary>
    public async Task UpdateAsync(User user, string? newPassword)
    {
        if (!string.IsNullOrWhiteSpace(newPassword))
            user.HashPassword = BCrypt.Net.BCrypt.HashPassword(newPassword);
        await _users.UpdateAsync(user);
    }

    /// <summary>Xóa người dùng theo mã nếu tồn tại.</summary>
    public async Task DeleteAsync(int id)
    {
        var user = await _users.GetByIdAsync(id);
        if (user == null) return;
        await _users.DeleteAsync(user);
    }

    /// <summary>Đổi mật khẩu sau khi kiểm tra khớp mật khẩu hiện tại.</summary>
    public async Task<bool> ChangePasswordAsync(int id, string currentPassword, string newPassword)
    {
        var user = await _users.GetByIdAsync(id);
        if (user == null || !BCrypt.Net.BCrypt.Verify(currentPassword, user.HashPassword))
            return false;

        user.HashPassword = BCrypt.Net.BCrypt.HashPassword(newPassword);
        await _users.UpdateAsync(user);
        return true;
    }

    /// <summary>Lấy hoặc tự tạo tài khoản Student khi đăng nhập qua Google/Firebase lần đầu.</summary>
    public async Task<User> ProvisionExternalAsync(string email, string fullName)
    {
        var existing = await _users.GetByEmailAsync(email);
        if (existing != null) return existing;

        var user = new User
        {
            Email = email,
            FullName = string.IsNullOrWhiteSpace(fullName) ? email : fullName,
            Role = Roles.Student,
            // Tài khoản social không dùng mật khẩu — đặt hash ngẫu nhiên để không ai login bằng password.
            HashPassword = BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString("N"))
        };
        await _users.AddAsync(user);
        return user;
    }

    /// <summary>Kiểm tra người dùng đã đủ họ tên, SĐT, ngày sinh, giới tính, địa chỉ (và MSSV nếu là sinh viên).</summary>
    public bool IsProfileComplete(User user)
    {
        if (string.IsNullOrWhiteSpace(user.FullName)
            || string.IsNullOrWhiteSpace(user.Phone)
            || string.IsNullOrWhiteSpace(user.Address)
            || !user.DateOfBirth.HasValue
            || !user.Gender.HasValue)
            return false;

        if (user.Role == Roles.Student && string.IsNullOrWhiteSpace(user.StudentCode))
            return false;

        return true;
    }
}
