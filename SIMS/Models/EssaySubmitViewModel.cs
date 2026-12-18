using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace SIMS.Models;

// [FORM NỘP BÀI TỰ LUẬN] form ở Views/Submission/Details.cshtml, nhận ở SubmissionController.SubmitEssay.
// Kiểm tra file PDF <= 5MB + chữ ký "%PDF-" nằm ở CourseworkFileRules (gọi từ SubmissionService).
public sealed class EssaySubmitViewModel
{
    [Range(1, int.MaxValue)]
    public int AssignmentId { get; set; }

    // File PDF bài làm.
    public IFormFile? File { get; set; }

    // Ghi chú cho GV, tối đa 2000 ký tự.
    [StringLength(2000, ErrorMessage = "Ghi chú tối đa 2000 ký tự")]
    public string? Note { get; set; }
}
