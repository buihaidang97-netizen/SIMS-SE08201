using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace SIMS.Models;

public sealed class GradeFormViewModel
{
    [Range(1, int.MaxValue)]
    public int SubmissionId { get; set; }

    [ModelBinder(typeof(InvariantDoubleModelBinder))]
    public double? Score { get; set; }

    [StringLength(2000, ErrorMessage = "Nhận xét tối đa 2000 ký tự")]
    public string? Feedback { get; set; }

    /// <summary>Gỡ bản bài đã vẽ chấm hiện có (khi không gửi trang mới).</summary>
    public bool RemoveAnnotation { get; set; }
}
