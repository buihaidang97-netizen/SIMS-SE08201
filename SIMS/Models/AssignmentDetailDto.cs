namespace SIMS.Models;

public sealed record AssignmentDetailDto(
    int AssignmentId,
    int ClassId,
    string ClassCode,
    int SubjectId,
    string SubjectName,
    int? TeacherId,
    string? TeacherName,
    string Title,
    string Type,
    string? Description,
    DateTime Deadline,
    double MaxScore,
    string? AttachmentPath,
    bool ShowAnswers,
    DateTime? GradesPublishedAt)
{
    public bool IsOpen { get; init; }
    public bool IsQuiz => AssignmentTypes.IsQuiz(Type);
    public string? AttachmentName => string.IsNullOrEmpty(AttachmentPath) ? null : StoredFileName.Display(AttachmentPath);
}
