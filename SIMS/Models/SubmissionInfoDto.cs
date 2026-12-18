namespace SIMS.Models;

// [DTO THÔNG TIN BÀI NỘP] Bài nộp + họ tên/mã SV/email (SubmissionRepository.GetInfoAsync).
// FileName: tên file hiển thị; GradedFileName: tên tải về của bản đã vẽ chấm, vd "bai-lam-da-cham.pdf".
public sealed record SubmissionInfoDto(
    int SubmissionId,
    int AssignmentId,
    int StudentId,
    string FullName,
    string? StudentCode,
    string Email,
    string Content,
    string? SubmitFilePath,
    DateTime SubmittedAt,
    double? Score,
    string? Feedback,
    DateTime? GradedAt,
    string? GradedFilePath = null)
{
    public string? FileName => string.IsNullOrEmpty(SubmitFilePath) ? null : StoredFileName.Display(SubmitFilePath);

    /// <summary>Tên tải về của bản PDF giảng viên đã vẽ chấm, vd "bai-lam-da-cham.pdf".</summary>
    public string? GradedFileName => string.IsNullOrEmpty(GradedFilePath) ? null
        : Path.GetFileNameWithoutExtension(FileName ?? "bai-lam") + "-da-cham.pdf";
}
