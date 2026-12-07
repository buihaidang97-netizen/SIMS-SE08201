namespace SIMS.Models;

public sealed class ReportPageViewModel
{
    public required ReportFilter Filter { get; init; }
    public required ReportOptionsDto Options { get; init; }
    public required ReportTable Table { get; init; }
    public IReadOnlyList<string> Tabs { get; init; } = [];
    public IReadOnlyList<ReportStat> Stats { get; init; } = [];
    public IReadOnlyList<ReportChart> Charts { get; init; } = [];
    public bool IsAdmin { get; init; }
}
