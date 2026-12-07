namespace SIMS.Models;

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
