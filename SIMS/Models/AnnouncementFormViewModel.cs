using System.ComponentModel.DataAnnotations;
namespace SIMS.Models;

public sealed class AnnouncementFormViewModel
{
    public Guid RequestId { get; set; } = Guid.NewGuid();
    [Required(ErrorMessage = "Nhập tiêu đề."), StringLength(500, ErrorMessage = "Tiêu đề tối đa 500 ký tự.")]
    public string Title { get; set; } = "";
    [Required(ErrorMessage = "Nhập nội dung."), StringLength(4000, ErrorMessage = "Nội dung tối đa 4000 ký tự.")]
    public string Body { get; set; } = "";
    public string Audience { get; set; } = "Class";
    public int? TargetId { get; set; }
}
