using System.ComponentModel.DataAnnotations;

namespace SIMS.Models;

public class AttendanceStudentFormViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Mã định danh sinh viên không hợp lệ.")]
    public int StudentId { get; set; }

    [Display(Name = "Trạng thái điểm danh")]
    [Required(ErrorMessage = "Chọn trạng thái điểm danh cho sinh viên.")]
    [RegularExpression("^[PAL]$", ErrorMessage = "Trạng thái điểm danh chỉ được là P, A hoặc L.")]
    public string? Status { get; set; }

    [Display(Name = "Ghi chú")]
    [StringLength(500, ErrorMessage = "Ghi chú không được quá 500 ký tự.")]
    public string? Note { get; set; }
}
