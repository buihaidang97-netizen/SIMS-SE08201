using System.ComponentModel.DataAnnotations;

namespace SIMS.Models;

public class ClassFormViewModel
{
    // 0 = mở lớp mới (có phần lịch), > 0 = sửa thông tin lớp (không sinh lại lịch).
    public int ClassId { get; set; }

    [Display(Name = "Mã lớp")]
    [Required(ErrorMessage = "Nhập mã lớp")]
    [StringLength(50, ErrorMessage = "Mã lớp tối đa 50 ký tự")]
    public string Code { get; set; } = "";

    [Display(Name = "Tên lớp")]
    [StringLength(191, ErrorMessage = "Tên lớp tối đa 191 ký tự")]
    public string? Name { get; set; }

    [Display(Name = "Chuyên ngành")]
    [Range(1, int.MaxValue, ErrorMessage = "Chọn chuyên ngành")]
    public int MajorId { get; set; }

    [Display(Name = "Môn học")]
    [Range(1, int.MaxValue, ErrorMessage = "Chọn môn học")]
    public int SubjectId { get; set; }

    [Display(Name = "Giảng viên phụ trách")]
    public int? TeacherId { get; set; }

    // Sức chứa và học kỳ chỉ có ở trang Sửa; khi mở lớp sức chứa lấy theo phòng, học kỳ để trống (null).
    // Trạng thái luôn tự tính theo ngày nên không có ô nhập.
    [Display(Name = "Sức chứa")]
    [Range(1, int.MaxValue, ErrorMessage = "Sức chứa phải lớn hơn 0")]
    public int Capacity { get; set; } = 40;

    [Display(Name = "Học kỳ")]
    [StringLength(20, ErrorMessage = "Học kỳ tối đa 20 ký tự")]
    public string? Semester { get; set; }

    // ---- Phần lịch (chỉ dùng khi mở lớp) ----

    [Display(Name = "Phòng học")]
    public int? RoomId { get; set; }

    [Display(Name = "Ngày bắt đầu")]
    [DataType(DataType.Date)]
    public DateTime? StartDate { get; set; }

    [Display(Name = "Tổng số buổi")]
    [Range(1, 200, ErrorMessage = "Tổng số buổi từ 1 đến 200")]
    public int TotalSessions { get; set; } = 15;

    // Các ô Thứ + Ca được chọn trên thời khóa biểu (input ẩn do JS ghi).
    public List<SchedulePick> Picks { get; set; } = [];

    // true khi người dùng xác nhận vẫn tạo lớp dù lịch trùng.
    public bool ConfirmConflicts { get; set; }

    // ---- Dữ liệu hiển thị ----
    public ClassFormOptions Options { get; set; } = ClassFormOptions.Empty;
    public IReadOnlyList<ScheduleConflictDto> Conflicts { get; set; } = [];

    public bool IsCreate => ClassId == 0;
}
