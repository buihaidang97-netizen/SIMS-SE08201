namespace SIMS.Models;

public class OtpViewModel
{
    public string Email { get; set; } = "";
    public int Length { get; set; } = 6;
    public string Purpose { get; set; } = "register";

    public string Title => Purpose == "reset" ? "Xác nhận email" : "Xác nhận đăng ký";
    public string Subtitle => Purpose == "reset"
        ? "Nhập mã gồm 6 số vừa gửi tới email để đặt lại mật khẩu."
        : "Nhập mã gồm 6 số vừa gửi tới email để hoàn tất đăng ký.";

    // Có giá trị khi chưa cấu hình SMTP: hiện mã ngay trên màn hình để test không cần mail.
    public string? DevCode { get; set; }
}
