namespace SIMS.Models;

public sealed record DashboardSessionItem(
    int ClassId,
    string ClassCode,
    string SubjectName,
    DateTime Date,
    int? SlotNumber,
    string? Room,
    string? Topic);

