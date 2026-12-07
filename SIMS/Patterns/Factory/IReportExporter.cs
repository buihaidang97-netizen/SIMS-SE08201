using SIMS.Models;

namespace SIMS.Patterns.Factory;

/// <summary>Một định dạng xuất báo cáo. Thêm định dạng mới = thêm class + 1 nhánh trong factory.</summary>
public interface IReportExporter
{
    string Format { get; }
    string ContentType { get; }
    string FileExtension { get; }

    byte[] Export(ReportTable table);
}
