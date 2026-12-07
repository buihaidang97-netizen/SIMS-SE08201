namespace SIMS.Models;

public sealed record DashboardAssignmentItem(
    string Title,
    string ClassCode,
    DateTime Deadline,
    bool Submitted,
    double? Score,
    double MaxScore);

