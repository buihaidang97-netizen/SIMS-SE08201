namespace SIMS.Models;

public sealed record AssignmentListItemDto(
    int AssignmentId,
    string Title,
    string Type,
    int ClassId,
    string ClassCode,
    string SubjectName,
    DateTime Deadline,
    double MaxScore,
    int StudentCount,
    int SubmittedCount,
    int GradedCount)
{
    public bool IsOpen { get; init; }
}
