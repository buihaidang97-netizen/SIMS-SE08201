using System.ComponentModel.DataAnnotations;

namespace SIMS.Models;

public class ProfileViewModel
{
    [Display(Name = "Họ tên")]
    public string? FullName { get; set; }

    [Required(ErrorMessage = "Nhập email")]
    [EmailAddress(ErrorMessage = "Email không hợp lệ")]
    [Display(Name = "Email (Gmail)")]
    public string Email { get; set; } = "";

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

    [StringLength(20, ErrorMessage = "MSSV tối đa 20 ký tự")]
    [Display(Name = "Mã sinh viên")]
    public string? StudentCode { get; set; }

    [Display(Name = "Chuyên ngành")]
    public int? MajorId { get; set; }

    public string? MajorName { get; set; }
    public List<MajorListItemDto> Majors { get; set; } = new();

    public string Role { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
