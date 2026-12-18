using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace SIMS.Models;

// [FORM ĐĂNG HỌC LIỆU] Validation bằng DataAnnotations: chọn lớp, tiêu đề <= 191, mô tả <= 1000.
// Controller bind với Prefix "Upload" (input name="Upload.Title"...). Kiểm tra file nằm ở CourseworkFileRules.
public sealed class MaterialUploadViewModel
{
    [Range(1, int.MaxValue, ErrorMessage = "Chọn lớp học")]
    public int ClassId { get; set; }

    [Required(ErrorMessage = "Nhập tiêu đề học liệu")]
    [StringLength(191, ErrorMessage = "Tiêu đề tối đa 191 ký tự")]
    public string Title { get; set; } = "";

    [StringLength(1000, ErrorMessage = "Mô tả tối đa 1000 ký tự")]
    public string? Description { get; set; }

    public IFormFile? File { get; set; }
}
