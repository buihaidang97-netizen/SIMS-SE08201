using System.ComponentModel.DataAnnotations;

namespace SIMS.Models;

public class AttendanceFormViewModel
{
    [StringLength(100)]
    public string? Search { get; set; }
    [RegularExpression("^(|open|done)$")]
    public string? Status { get; set; }
    public bool AllClasses { get; set; }
    /// <summary>Trang mở phiếu (vd chi tiết Lớp phụ trách) để nút "Quay lại lớp" trở về; chỉ nhận URL nội bộ.</summary>
    [StringLength(300)]
    public string? ReturnUrl { get; set; }

    [Display(Name = "Lớp học")]
    [Range(1, int.MaxValue, ErrorMessage = "Chọn lớp học hợp lệ.")]
    public int ClassRoomId { get; set; }

    [Display(Name = "Buổi học")]
    [Range(1, int.MaxValue, ErrorMessage = "Chọn buổi học hợp lệ.")]
    public int ClassSessionId { get; set; }

    [Required(ErrorMessage = "Thiếu danh sách sinh viên điểm danh.")]
    [MinLength(1, ErrorMessage = "Danh sách điểm danh phải có ít nhất một sinh viên.")]
    public List<AttendanceStudentFormViewModel> Students { get; set; } = new();
}
