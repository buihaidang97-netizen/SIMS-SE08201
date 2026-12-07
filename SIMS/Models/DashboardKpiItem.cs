namespace SIMS.Models;

public sealed record DashboardKpiItem(
    string Label,
    string Value,
    string Subtext,
    string Icon,
    string Tone = "emerald",
    string? Url = null);

