using System.ComponentModel.DataAnnotations;

namespace SIMS.Models;

public class RegisterViewModel
{
    [Required(ErrorMessage = "Nhập họ tên")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Nhập email")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    public string Email { get; set; } = "";

    [Required(ErrorMessage = "Nhập số điện thoại")]
    [Phone(ErrorMessage = "Số điện thoại không hợp lệ")]
    [Display(Name = "Số điện thoại")]
    public string Phone { get; set; } = "";

    [Display(Name = "Mã sinh viên")]
    public string? StudentCode { get; set; }

    [Required(ErrorMessage = "Chọn chuyên ngành")]
    [Display(Name = "Chuyên ngành")]
    public int? MajorId { get; set; }

    [Required(ErrorMessage = "Nhập mật khẩu")]
    [MinLength(6, ErrorMessage = "Mật khẩu tối thiểu 6 ký tự")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = "";

    [Required(ErrorMessage = "Nhập lại mật khẩu")]
    [Compare(nameof(Password), ErrorMessage = "Mật khẩu nhập lại không khớp")]
    [DataType(DataType.Password)]
    public string ConfirmPassword { get; set; } = "";

    [AllowedValues(true, ErrorMessage = "Vui lòng xem hết chính sách sử dụng.")]
    public bool RulesViewed { get; set; }

    [AllowedValues(true, ErrorMessage = "Bạn cần đồng ý với nội quy để đăng ký.")]
    public bool AcceptRules { get; set; }
}
