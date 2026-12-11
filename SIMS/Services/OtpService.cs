using System.Security.Cryptography;
using System.Text.Json;
using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Services;

public class OtpService : IOtpService
{
    private const string PendingKey = "pending_otp";
    private const string ResetOkKey = "reset_ok";
    private const int OtpLength = 6;
    private const int MaxAttempts = 5;
    private static readonly TimeSpan OtpLifetime = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan ResendCooldown = TimeSpan.FromSeconds(45);

    private readonly IHttpContextAccessor _http;
    private readonly IEmailSender _email;
    private readonly IPasswordHasher _hasher;

    public OtpService(IHttpContextAccessor http, IEmailSender email, IPasswordHasher? hasher = null)
    {
        _http = http;
        _email = email;
        _hasher = hasher ?? new BCryptPasswordHasher();
    }

    private ISession Session => _http.HttpContext?.Session
        ?? throw new InvalidOperationException("Session không khả dụng.");

    /// <summary>Sinh mã OTP 6 số, lưu vào Session với hạn 2 phút và gửi email xác thực.</summary>
    public async Task IssueAsync(PendingOtp pending)
    {
        var now = DateTime.UtcNow;
        pending.Code = NewCode();
        pending.ExpiresAt = now.Add(OtpLifetime);
        pending.LastSentAtUtc = now;
        Save(pending);

        var body = $"<p>Mã xác thực SIMS của bạn là:</p>"
                 + $"<p style=\"font-size:28px;font-weight:700;letter-spacing:6px\">{pending.Code}</p>"
                 + $"<p>Mã có hiệu lực trong {OtpLifetime.TotalMinutes:0} phút.</p>";
        await _email.SendAsync(pending.Email, "Mã xác thực SIMS", body);
    }

    /// <summary>Tạo phiên OTP mẫu phục vụ màn hình xem trước trong môi trường phát triển.</summary>
    public OtpViewModel CreatePreview()
    {
        var now = DateTime.UtcNow;
        var pending = new PendingOtp
        {
            Purpose = "register",
            Email = $"otptest_{Guid.NewGuid():N}@sims.local",
            Code = NewCode(),
            ExpiresAt = now.Add(OtpLifetime),
            LastSentAtUtc = now,
            FullName = "Người Thử",
            Phone = "0900000000",
            PasswordHash = _hasher.Hash("preview123")
        };
        Save(pending);

        return new OtpViewModel
        {
            Email = "ban@example.com",
            Length = OtpLength,
            Purpose = "register",
            DevCode = pending.Code
        };
    }

    /// <summary>Đọc phiên OTP đang chờ xác nhận trong Session hiện tại.</summary>
    public PendingOtp? GetCurrent()
    {
        var json = Session.GetString(PendingKey);
        return string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<PendingOtp>(json);
    }

    /// <summary>Kiểm tra mã OTP: xử lý thiếu phiên, quá hạn 2 phút và giới hạn 5 lần nhập sai.</summary>
    public OtpVerifyResult Verify(string? code)
    {
        var pending = GetCurrent();
        if (pending == null)
            return new OtpVerifyResult(OtpStatus.Missing);

        if (DateTime.UtcNow > pending.ExpiresAt)
        {
            Clear();
            return new OtpVerifyResult(OtpStatus.Expired, pending);
        }

        if ((code ?? "").Trim() != pending.Code)
        {
            pending.Attempts++;
            if (pending.Attempts >= MaxAttempts)
            {
                Clear();
                return new OtpVerifyResult(OtpStatus.TooManyAttempts, pending);
            }
            Save(pending);
            return new OtpVerifyResult(OtpStatus.Invalid, pending, MaxAttempts - pending.Attempts);
        }

        return new OtpVerifyResult(OtpStatus.Ok, pending);
    }

    /// <summary>Trả về số giây còn lại trước khi được phép gửi lại OTP (0 nếu được gửi ngay).</summary>
    public int GetResendCooldownSeconds(PendingOtp pending)
    {
        if (pending.LastSentAtUtc == default) return 0;
        var remaining = (pending.LastSentAtUtc + ResendCooldown) - DateTime.UtcNow;
        return remaining > TimeSpan.Zero ? (int)Math.Ceiling(remaining.TotalSeconds) : 0;
    }

    /// <summary>Dựng ViewModel hiển thị trang nhập OTP (kèm DevCode khi chưa cấu hình SMTP).</summary>
    public OtpViewModel BuildViewModel(PendingOtp pending) => new()
    {
        Email = pending.Email,
        Length = OtpLength,
        Purpose = pending.Purpose,
        DevCode = _email.IsConfigured ? null : pending.Code
    };

    /// <summary>Xóa phiên OTP khỏi Session sau khi xác minh xong hoặc hết hiệu lực.</summary>
    public void Clear() => Session.Remove(PendingKey);

    /// <summary>Đánh dấu email đã xác minh OTP thành công cho luồng đặt lại mật khẩu.</summary>
    public void MarkResetVerified(string email) => Session.SetString(ResetOkKey, email);

    /// <summary>Lấy email đã xác minh OTP đặt lại mật khẩu từ Session (null nếu chưa xác minh).</summary>
    public string? GetVerifiedResetEmail() => Session.GetString(ResetOkKey);

    /// <summary>Xóa trạng thái đặt lại mật khẩu khỏi Session sau khi hoàn tất.</summary>
    public void ClearResetVerified() => Session.Remove(ResetOkKey);

    private void Save(PendingOtp pending) =>
        Session.SetString(PendingKey, JsonSerializer.Serialize(pending));

    private static string NewCode() =>
        RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D" + OtpLength);
}

