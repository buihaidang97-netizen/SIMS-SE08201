namespace SIMS.Models;

/// <summary>Bảng báo cáo đã định dạng sẵn thành chữ, độc lập với định dạng xuất (CSV/PDF).</summary>
public sealed record ReportTable(
    string Title,
    string FileBaseName,
    IReadOnlyList<string> Columns,
    IReadOnlyList<IReadOnlyList<string>> Rows,
    DateTime GeneratedAt,
    string? Subtitle = null);
