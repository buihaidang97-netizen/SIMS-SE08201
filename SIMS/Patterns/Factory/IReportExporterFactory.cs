namespace SIMS.Patterns.Factory;

public interface IReportExporterFactory
{
    /// <summary>Trả bộ xuất theo định dạng (csv/pdf, không phân biệt hoa thường); định dạng lạ ném NotSupportedException.</summary>
    IReportExporter Create(string? format);
}
