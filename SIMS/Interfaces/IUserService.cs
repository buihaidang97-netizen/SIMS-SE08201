using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface IUserService
{
    Task<User?> LoginAsync(string email, string password);
    Task<bool> EmailExistsAsync(string email);
    Task<User?> GetByEmailAsync(string email);
    Task<List<User>> GetAllAsync();
    Task<User?> GetByIdAsync(int id);
    Task CreateAsync(User user, string password);
    Task UpdateAsync(User user, string? newPassword);
    Task DeleteAsync(int id);
    Task<bool> ChangePasswordAsync(int id, string currentPassword, string newPassword);

    // Đăng nhập mạng xã hội (Firebase): tìm user theo email, chưa có thì tạo mới
    // dưới vai trò Sinh viên. Trả về user để cấp cookie.
    Task<User> ProvisionExternalAsync(string email, string fullName);

    // Kiểm tra người dùng đã điền đủ thông tin cá nhân bắt buộc chưa.
    bool IsProfileComplete(User user);
}
