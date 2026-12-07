namespace SIMS.Patterns.Factory;

/// <summary>
/// Factory Method: nơi duy nhất biết định dạng nào ứng với class nào.
/// ReportService chỉ làm việc với IReportExporter nên không cần sửa khi thêm định dạng.
/// </summary>
public sealed class ReportExporterFactory : IReportExporterFactory
{
    public const string Csv = "csv";
    public const string Pdf = "pdf";

    public IReportExporter Create(string? format) => format?.Trim().ToLowerInvariant() switch
    {
        Csv => new CsvReportExporter(),
        Pdf => new PdfReportExporter(),
        _ => throw new NotSupportedException($"Định dạng báo cáo '{format}' không được hỗ trợ.")
    };
}
