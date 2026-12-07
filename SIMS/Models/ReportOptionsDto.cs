namespace SIMS.Models;

public sealed record ReportOptionsDto(
    IReadOnlyList<ReportOptionItem> Majors,
    IReadOnlyList<ReportOptionItem> Subjects,
    IReadOnlyList<ReportOptionItem> Classes,
    IReadOnlyList<ReportOptionItem> Teachers);
