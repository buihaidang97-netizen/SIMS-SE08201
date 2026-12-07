namespace SIMS.Models;

public sealed record DashboardChartData(
    string Id,
    string Title,
    string Subtitle,
    string Type,
    List<string> Labels,
    List<double> Values,
    List<string> Colors);

