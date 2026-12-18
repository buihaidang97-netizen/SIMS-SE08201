namespace SIMS.Models;

// [DỮ LIỆU 1 BIỂU ĐỒ] View chuyển thành JSON, wwwroot/js/report-charts.js vẽ bằng Chart.js.
/// <summary>Dữ liệu cho Chart.js: Type là "bar" hoặc "doughnut".</summary>
public sealed record ReportChart(string Type, string Title, IReadOnlyList<string> Labels, IReadOnlyList<double> Values);
