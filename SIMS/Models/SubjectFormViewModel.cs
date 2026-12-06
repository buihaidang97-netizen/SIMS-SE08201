using System.ComponentModel.DataAnnotations;

namespace SIMS.Models;

public class SubjectFormViewModel
{
    // 0 = thêm mới, > 0 = đang sửa.
    public int SubjectId { get; set; }

    [Display(Name = "Mã môn học")]
    [Required(ErrorMessage = "Nhập mã môn học")]
    [StringLength(20, ErrorMessage = "Mã tối đa 20 ký tự")]
    public string Code { get; set; } = "";

    [Display(Name = "Tên môn học")]
    [Required(ErrorMessage = "Nhập tên môn học")]
    [StringLength(200, ErrorMessage = "Tên tối đa 200 ký tự")]
    public string Name { get; set; } = "";

    // Không giới hạn trên; chỉ chặn 0 hoặc số âm.
    [Display(Name = "Số tín chỉ")]
    [Range(1, int.MaxValue, ErrorMessage = "Số tín chỉ phải lớn hơn 0")]
    public int Credits { get; set; } = 3;

    [Display(Name = "Chuyên ngành")]
    [Range(1, int.MaxValue, ErrorMessage = "Chọn chuyên ngành")]
    public int MajorId { get; set; }

    // Chỉ là thông tin tham khảo cho người xếp sinh viên vào lớp, không ràng buộc gì.
    [Display(Name = "Môn tiên quyết")]
    public int? PrerequisiteId { get; set; }

    [Display(Name = "Mô tả đề cương")]
    [StringLength(1000, ErrorMessage = "Mô tả tối đa 1000 ký tự")]
    public string? Description { get; set; }

    // Dữ liệu dropdown, Controller nạp lại mỗi lần hiện form.
    public IReadOnlyList<SubjectOptionDto> MajorOptions { get; set; } = [];
    public IReadOnlyList<SubjectOptionDto> PrerequisiteOptions { get; set; } = [];
}
