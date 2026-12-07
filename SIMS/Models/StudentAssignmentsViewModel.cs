namespace SIMS.Models;

public sealed class StudentAssignmentsViewModel
{
    public StudentAssignmentFilter Filter { get; init; } = new();
    public IReadOnlyList<StudentAssignmentItem> Items { get; init; } = [];
    public IReadOnlyList<(int ClassId, string ClassCode)> Classes { get; init; } = [];
}
