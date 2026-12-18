using SIMS.Models;
using SIMS.Patterns.Strategy;

namespace SIMS.Interfaces;

// [INTERFACE SERVICE CHẤM ĐIỂM] Cài đặt: SIMS/Services/GradingService.cs (nơi dùng STRATEGY PATTERN).
// Dùng ở GradingController và SubmissionService (chấm quiz khi SV nộp).

/// <summary>Chấm bài theo loại (Strategy), bảng chấm của giảng viên và công bố điểm.</summary>
public interface IGradingService
{
    /// <summary>Chọn grader theo Assignment.Type rồi chấm; loại bài không có grader ném NotSupportedException.</summary>
    GradeOutcome Grade(string assignmentType, GradingInput input);

    // Bảng chấm (/Grading/Index/{id}).
    Task<GradingBoardViewModel?> GetBoardAsync(int teacherId, int assignmentId, string? filter, string? search);
    // Trang chấm 1 bài (/Grading/Submission/{id}).
    Task<GradeSubmissionViewModel?> GetSubmissionAsync(int teacherId, int submissionId);
    /// <summary>Lưu điểm/nhận xét; bài tự luận có thể kèm các trang đã vẽ chấm (ảnh) để ghép thành PDF bài đã chấm.</summary>
    Task<CourseworkResult> GradeAsync(int teacherId, int submissionId, double? score, string? feedback,
        IReadOnlyList<UploadedFile>? annotatedPages = null, bool removeAnnotation = false);
    // Công bố điểm.
    Task<CourseworkResult> PublishAsync(int teacherId, int assignmentId);
    // GV tải file gốc / bản đã chấm.
    Task<StoredFile?> OpenSubmissionFileAsync(int teacherId, int submissionId);
    Task<StoredFile?> OpenGradedFileAsync(int teacherId, int submissionId);
}
