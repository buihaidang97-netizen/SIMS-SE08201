namespace SIMS.Patterns.Factory;

// ============================================================================
// [FACTORY PATTERN - FACTORY CỤ THỂ]  *** File trọng tâm khi thầy hỏi Factory ***
// Nhận chuỗi định dạng ("csv"/"pdf") -> trả về đối tượng xuất file tương ứng.
// ReportService KHÔNG dùng "new CsvReportExporter()" trực tiếp mà gọi _factory.Create(format)
// -> việc chọn class nằm ở 1 chỗ duy nhất; thêm định dạng mới (vd Excel) chỉ thêm 1 class + 1 nhánh switch.
// Định dạng lạ -> NotSupportedException -> ReportController bắt lỗi và trả HTTP 400.
// Đăng ký DI dạng Singleton trong Program.cs (không có trạng thái nên dùng chung 1 đối tượng).
// ============================================================================

/// <summary>
/// Factory Method: nơi duy nhất biết định dạng nào ứng với class nào.
/// ReportService chỉ làm việc với IReportExporter nên không cần sửa khi thêm định dạng.
/// </summary>
public sealed class ReportExporterFactory : IReportExporterFactory
{
    // Hằng số tên định dạng (dùng chung ở exporter, view, test).
    public const string Csv = "csv";
    public const string Pdf = "pdf";

    // Chuẩn hóa (bỏ khoảng trắng, chữ thường) rồi chọn class bằng switch expression.
    public IReportExporter Create(string? format) => format?.Trim().ToLowerInvariant() switch
    {
        Csv => new CsvReportExporter(),
        Pdf => new PdfReportExporter(),
        _ => throw new NotSupportedException($"Định dạng báo cáo '{format}' không được hỗ trợ.")
    };
}
