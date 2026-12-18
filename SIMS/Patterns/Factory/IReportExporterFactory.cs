namespace SIMS.Patterns.Factory;

// [FACTORY PATTERN - INTERFACE FACTORY] ReportService phụ thuộc interface này (inject qua DI),
// nên khi viết Unit Test có thể thay bằng factory giả.
public interface IReportExporterFactory
{
    /// <summary>Trả bộ xuất theo định dạng (csv/pdf, không phân biệt hoa thường); định dạng lạ ném NotSupportedException.</summary>
    IReportExporter Create(string? format);
}
