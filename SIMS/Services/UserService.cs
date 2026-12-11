using SIMS.Interfaces;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public class UserService : IUserService, IAuthUserService, IProfileService
{
    private readonly IUserRepository _users;
    private readonly IPasswordHasher _hasher;

    public UserService(IUserRepository users, IPasswordHasher? hasher = null)
    {
        _users = users;
        _hasher = hasher ?? new BCryptPasswordHasher();
    }

    /// <summary>Xác thực email và mật khẩu bằng IPasswordHasher; trả về null nếu sai.</summary>
    public async Task<User?> LoginAsync(string email, string password)
    {
        var user = await _users.GetByEmailAsync(email);
        if (user == null) return null;
        return _hasher.Verify(password, user.HashPassword) ? user : null;
    }

    public Task<bool> EmailExistsAsync(string email) => _users.EmailExistsAsync(email);

    public Task<bool> StudentCodeExistsAsync(string studentCode, int? excludeUserId = null) =>
        _users.StudentCodeExistsAsync(studentCode.Trim().ToUpperInvariant(), excludeUserId);

    public Task<User?> GetByEmailAsync(string email) => _users.GetByEmailAsync(email);

    public Task<List<User>> GetAllAsync() => _users.GetAllAsync();

    /// <summary>Tìm kiếm người dùng theo tên/email/MSSV và lọc theo vai trò, trạng thái, chuyên ngành.</summary>
    public Task<List<User>> SearchAsync(
        string? query,
        string? role,
        string? status,
        int? majorId,
        IReadOnlyCollection<string>? allowedStatuses = null) =>
        _users.SearchAsync(query, role, status, majorId, allowedStatuses);

    public Task<int> CountByStatusAsync(string status) => _users.CountByStatusAsync(status);

    /// <summary>Tự động xóa các đơn đăng ký chưa duyệt (Pending) hoặc bị từ chối (Rejected) quá số ngày lưu giữ.</summary>
    public Task<int> PurgeExpiredRejectedAsync(int retentionDays = 7) =>
        _users.DeleteExpiredRejectedAsync(DateTime.Now.AddDays(-Math.Max(1, retentionDays)));

    public Task<User?> GetByIdAsync(int id) => _users.GetByIdAsync(id);

    /// <summary>Tạo người dùng mới; chặn trùng email/MSSV và băm mật khẩu qua IPasswordHasher.</summary>
    public Task CreateAsync(User user, string password) =>
        CreateWithHashAsync(user, _hasher.Hash(password));

    /// <summary>Tạo người dùng mới với mật khẩu đã băm sẵn (dùng cho luồng xác minh OTP).</summary>
    public async Task CreateWithHashAsync(User user, string passwordHash)
    {
        user.Email = user.Email.Trim();
        user.StudentCode = NormalizeStudentCode(user.Role, user.StudentCode);

        if (await _users.EmailExistsAsync(user.Email))
            throw new InvalidOperationException($"Email {user.Email} đã được đăng ký.");
        if (!string.IsNullOrEmpty(user.StudentCode) && await _users.StudentCodeExistsAsync(user.StudentCode))
            throw new InvalidOperationException($"Mã sinh viên {user.StudentCode} đã được đăng ký.");

        user.HashPassword = passwordHash;
        await _users.AddAsync(user);
    }

    /// <summary>Cập nhật thông tin người dùng; chặn trùng email/MSSV và chỉ băm lại mật khẩu khi có truyền mới.</summary>
    public async Task UpdateAsync(User user, string? newPassword)
    {
        user.Email = user.Email.Trim();
        user.StudentCode = NormalizeStudentCode(user.Role, user.StudentCode);

        if (await _users.EmailExistsAsync(user.Email, user.UserId))
            throw new InvalidOperationException($"Email {user.Email} đã được đăng ký.");
        if (!string.IsNullOrEmpty(user.StudentCode) && await _users.StudentCodeExistsAsync(user.StudentCode, user.UserId))
            throw new InvalidOperationException($"Mã sinh viên {user.StudentCode} đã được đăng ký.");

        if (!string.IsNullOrWhiteSpace(newPassword))
            user.HashPassword = _hasher.Hash(newPassword);
        user.UpdatedAt = DateTime.Now;
        await _users.UpdateAsync(user);
    }

    private static string? NormalizeStudentCode(string role, string? code) =>
        role == Roles.Student && !string.IsNullOrWhiteSpace(code)
            ? code.Trim().ToUpperInvariant()
            : null;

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
        if (user == null || !_hasher.Verify(currentPassword, user.HashPassword))
            return false;

        user.HashPassword = _hasher.Hash(newPassword);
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
            // Sinh viên tự đăng ký qua Google nằm ở hàng chờ phê duyệt (Pending) cho tới khi Admin duyệt.
            Status = UserStatuses.Pending,
            // Tài khoản social không dùng mật khẩu — đặt hash ngẫu nhiên để không ai login bằng password.
            HashPassword = _hasher.Hash(Guid.NewGuid().ToString("N"))
        };
        await _users.AddAsync(user);
        return user;
    }

    /// <summary>Đổi trạng thái tài khoản giữa Active và Inactive; trả về false nếu không tìm thấy.</summary>
    public async Task<bool> ToggleStatusAsync(int id)
    {
        var user = await _users.GetByIdAsync(id);
        if (user == null) return false;

        var next = user.Status == UserStatuses.Active ? UserStatuses.Inactive : UserStatuses.Active;
        return await SetStatusAsync(id, next);
    }

    /// <summary>Cập nhật trạng thái tài khoản (Active / Inactive / Rejected) cho quy trình duyệt Admin.</summary>
    public async Task<bool> SetStatusAsync(int id, string status)
    {
        if (!UserStatuses.All.Contains(status))
            throw new ArgumentException($"Trạng thái không hợp lệ: {status}", nameof(status));

        var user = await _users.GetByIdAsync(id);
        if (user == null) return false;

        user.Status = status;
        user.UpdatedAt = DateTime.Now;
        await _users.UpdateAsync(user);
        return true;
    }

    /// <summary>Kiểm tra người dùng đã đủ họ tên, SĐT, ngày sinh, giới tính, địa chỉ (và MSSV + chuyên ngành nếu là sinh viên).</summary>
    public bool IsProfileComplete(User user)
    {
        if (string.IsNullOrWhiteSpace(user.FullName)
            || string.IsNullOrWhiteSpace(user.Phone)
            || string.IsNullOrWhiteSpace(user.Address)
            || !user.DateOfBirth.HasValue
            || !user.Gender.HasValue)
            return false;

        if (user.Role == Roles.Student && (string.IsNullOrWhiteSpace(user.StudentCode) || !user.MajorId.HasValue))
            return false;

        return true;
    }
}
