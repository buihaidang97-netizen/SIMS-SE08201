using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Http;

namespace SIMS.Models;

public sealed class AssignmentFormViewModel
{
    public int? AssignmentId { get; set; }

    [Range(1, int.MaxValue, ErrorMessage = "Chọn lớp áp dụng")]
    public int ClassId { get; set; }

    [Required(ErrorMessage = "Nhập tiêu đề bài tập")]
    [StringLength(200, ErrorMessage = "Tiêu đề tối đa 200 ký tự")]
    public string Title { get; set; } = "";

    [Required]
    public string Type { get; set; } = AssignmentTypes.Essay;

    [Required(ErrorMessage = "Chọn hạn nộp")]
    public DateTime? Deadline { get; set; }

    [Range(1, 1000, ErrorMessage = "Thang điểm từ 1 đến 1000")]
    [ModelBinder(typeof(InvariantDoubleModelBinder))]
    public double MaxScore { get; set; } = 10;

    [StringLength(4000, ErrorMessage = "Mô tả tối đa 4000 ký tự")]
    public string? Description { get; set; }

    public bool ShowAnswers { get; set; } = true;
    public bool RemoveAttachment { get; set; }
    public IFormFile? Attachment { get; set; }

    public List<QuestionFormViewModel> Questions { get; set; } = [];

    // Chỉ để hiển thị, không tin giá trị gửi lên.
    public IReadOnlyList<CourseClassOptionDto> Classes { get; set; } = [];
    public bool HasSubmissions { get; set; }
    public string? CurrentAttachmentName { get; set; }

    public bool IsEdit => AssignmentId.HasValue;

    public AssignmentSaveRequest ToRequest() => new(AssignmentId, ClassId, Title, Type, Description, Deadline, MaxScore,
        ShowAnswers, RemoveAttachment, Questions.Select(q => q.ToInput()).ToList());
}
