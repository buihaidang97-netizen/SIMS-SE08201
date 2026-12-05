namespace SIMS.Interfaces;

public interface IEmailSender
{
    bool IsConfigured { get; }

    // Trả về true nếu đã gửi qua SMTP; false khi chưa cấu hình (chế độ dev, mã hiện trên màn hình).
    Task<bool> SendAsync(string toEmail, string subject, string htmlBody);
}
