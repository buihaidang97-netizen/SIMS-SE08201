namespace SIMS.Models;

// [DTO BÀI TẬP + BÀI NỘP CỦA 1 SV] Kết quả LEFT JOIN ở SubmissionRepository.ListForStudentAsync (chưa nộp thì các cột bài nộp = null).
/// <summary>Bài tập của lớp sinh viên đang học (hoặc đã nộp trước khi rút lớp) kèm bài nộp của chính sinh viên đó.</summary>
public sealed record StudentAssignmentRowDto(
    int AssignmentId,
    string Title,
    string Type,
    int ClassId,
    string ClassCode,
    string SubjectName,
    DateTime Deadline,
    double MaxScore,
    DateTime? GradesPublishedAt,
    bool IsEnrolled,
    int? SubmissionId,
    DateTime? SubmittedAt,
    double? Score,
    string? Feedback,
    string? SubmitFilePath);
