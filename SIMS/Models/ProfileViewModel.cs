using System.ComponentModel.DataAnnotations;

namespace SIMS.Models;

public class ProfileViewModel
{
    [Required(ErrorMessage = "Nhập họ tên")]
    [Display(Name = "Họ tên")]
    public string FullName { get; set; } = "";

    [Phone(ErrorMessage = "Số điện thoại không hợp lệ")]
    [Display(Name = "Số điện thoại")]
    public string? Phone { get; set; }

    [Display(Name = "Địa chỉ")]
    public string? Address { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Ngày sinh")]
    public DateTime? DateOfBirth { get; set; }

    [Display(Name = "Giới tính")]
    public int? Gender { get; set; }

    // Chỉ để hiển thị, không cho sửa (email là tài khoản đăng nhập).
    public string Email { get; set; } = "";
    public string Role { get; set; } = "";
    public string? StudentCode { get; set; }
    public DateTime CreatedAt { get; set; }
}
