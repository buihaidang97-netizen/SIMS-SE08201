using System.ComponentModel.DataAnnotations;

namespace SIMS.Models;

public class AttendanceFormViewModel
{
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
