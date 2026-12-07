namespace SIMS.Models;

// Lưu tạm thông tin đang chờ xác nhận OTP trong Session (không lưu mật khẩu dạng rõ).
public class PendingOtp
{
    public string Purpose { get; set; } = "";
    public string Email { get; set; } = "";
    public string Code { get; set; } = "";
    public DateTime ExpiresAt { get; set; }
    public DateTime LastSentAtUtc { get; set; }
    public int Attempts { get; set; }

    public string? FullName { get; set; }
    public string? Phone { get; set; }
    public string? StudentCode { get; set; }
    public int? MajorId { get; set; }
    public string? PasswordHash { get; set; }
}
