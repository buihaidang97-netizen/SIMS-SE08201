namespace SIMS.Models;

// Lưu tạm trong session cho cả hai luồng cần mã OTP:
//   - "register": xác nhận email khi đăng ký (kèm dữ liệu tài khoản, tạo user sau khi đúng mã)
//   - "reset": quên mật khẩu (chỉ cần email; đúng mã thì cho đặt mật khẩu mới)
public class PendingOtp
{
    public string Purpose { get; set; } = "register";
    public string Email { get; set; } = "";
    public string Code { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public int Attempts { get; set; }

    // Chỉ dùng cho "register"
    public string? FullName { get; set; }
    public string? Phone { get; set; }
    public string? StudentCode { get; set; }
    public string? Password { get; set; }
}
