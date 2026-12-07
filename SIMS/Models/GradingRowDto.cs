namespace SIMS.Models;

/// <summary>Một dòng bảng chấm: sinh viên trong lớp (hoặc đã rút lớp nhưng còn bài nộp) và bài nộp nếu có.</summary>
public sealed record GradingRowDto(
    int StudentId,
    string FullName,
    string? StudentCode,
    string Email,
    bool IsEnrolled,
    int? SubmissionId,
    DateTime? SubmittedAt,
    string? SubmitFilePath,
    double? Score)
{
    public bool HasSubmitted => SubmissionId.HasValue;
    public bool IsGraded => Score.HasValue;
    public bool IsWaiting => HasSubmitted && !IsGraded;
}
