using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace SIMS.Models;

// [FORM CHẤM ĐIỂM] form ở Views/Grading/Submission.cshtml, nhận ở GradingController.Grade (POST).
// Kiểm tra điểm 0..MaxScore nằm ở EssayGrader (Strategy), không ở đây.
public sealed class GradeFormViewModel
{
    [Range(1, int.MaxValue)]
    public int SubmissionId { get; set; }

    // Điểm GV nhập (số thực, đọc "8.5" theo InvariantCulture).
    [ModelBinder(typeof(InvariantDoubleModelBinder))]
    public double? Score { get; set; }

    // Nhận xét tối đa 2000 ký tự.
    [StringLength(2000, ErrorMessage = "Nhận xét tối đa 2000 ký tự")]
    public string? Feedback { get; set; }

    /// <summary>Gỡ bản bài đã vẽ chấm hiện có (khi không gửi trang mới).</summary>
    public bool RemoveAnnotation { get; set; }
}
