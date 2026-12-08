using System.ComponentModel.DataAnnotations;

namespace SIMS.Models;

public class UserFormViewModel
{
    public int UserId { get; set; }

    [Required(ErrorMessage = "Nhập họ tên")]
    public string FullName { get; set; } = "";

    [Required(ErrorMessage = "Nhập email")]
    [EmailAddress]
    public string Email { get; set; } = "";

    [Required]
    public string Role { get; set; } = SimsDB.Entities.Roles.Student;

    public string? StudentCode { get; set; }

    public int? MajorId { get; set; }

    [Phone(ErrorMessage = "Số điện thoại không hợp lệ")]
    public string? Phone { get; set; }

    public List<MajorListItemDto> Majors { get; set; } = new();

    // Tạo mới: bắt buộc. Sửa: để trống nếu không đổi mật khẩu.
    [DataType(DataType.Password)]
    public string? Password { get; set; }
}
