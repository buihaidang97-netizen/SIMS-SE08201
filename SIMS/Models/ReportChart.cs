namespace SIMS.Models;

/// <summary>Dữ liệu cho Chart.js: Type là "bar" hoặc "doughnut".</summary>
public sealed record ReportChart(string Type, string Title, IReadOnlyList<string> Labels, IReadOnlyList<double> Values);
