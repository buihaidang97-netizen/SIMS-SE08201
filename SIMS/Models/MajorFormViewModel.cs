using System.ComponentModel.DataAnnotations;

namespace SIMS.Models;

public class MajorFormViewModel
{
    // 0 = thêm mới, > 0 = đang sửa.
    public int MajorId { get; set; }

    [Display(Name = "Mã chuyên ngành")]
    [Required(ErrorMessage = "Nhập mã chuyên ngành")]
    [StringLength(20, ErrorMessage = "Mã tối đa 20 ký tự")]
    public string Code { get; set; } = "";

    [Display(Name = "Tên chuyên ngành")]
    [Required(ErrorMessage = "Nhập tên chuyên ngành")]
    [StringLength(200, ErrorMessage = "Tên tối đa 200 ký tự")]
    public string Name { get; set; } = "";

    [Display(Name = "Mô tả chương trình đào tạo")]
    [StringLength(1000, ErrorMessage = "Mô tả tối đa 1000 ký tự")]
    public string? Description { get; set; }
}
