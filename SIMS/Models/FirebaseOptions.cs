namespace SIMS.Models;

// Cấu hình web của Firebase (dán từ Firebase Console). Đây là config công khai,
// không phải secret. Để trống thì nút đăng nhập mạng xã hội sẽ tắt.
public class FirebaseOptions
{
    public string ApiKey { get; set; } = "";
    public string AuthDomain { get; set; } = "";
    public string ProjectId { get; set; } = "";
    public string AppId { get; set; } = "";
    public string MessagingSenderId { get; set; } = "";
    public string StorageBucket { get; set; } = "";

    public bool Enabled => !string.IsNullOrWhiteSpace(ProjectId) && !string.IsNullOrWhiteSpace(ApiKey);
}
