namespace SIMS.Models;

// [BẢNG BÁO CÁO] Đã định dạng sẵn thành chữ -> dùng chung cho bảng trên web VÀ cho CsvReportExporter/PdfReportExporter (Factory).
// FileBaseName: phần đầu tên file khi xuất, vd "bao-cao-diem-so".
/// <summary>Bảng báo cáo đã định dạng sẵn thành chữ, độc lập với định dạng xuất (CSV/PDF).</summary>
public sealed record ReportTable(
    string Title,
    string FileBaseName,
    IReadOnlyList<string> Columns,
    IReadOnlyList<IReadOnlyList<string>> Rows,
    DateTime GeneratedAt,
    string? Subtitle = null);
