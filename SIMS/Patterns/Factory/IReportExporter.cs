using SIMS.Models;

namespace SIMS.Patterns.Factory;

// ============================================================================
// [FACTORY PATTERN - INTERFACE SẢN PHẨM]  *** Thầy hỏi "Factory ở đâu" thì chỉ thư mục Patterns/Factory ***
// Các thành phần của pattern trong project:
//   - Product (interface)     : IReportExporter (file này)
//   - Concrete Product        : CsvReportExporter, PdfReportExporter
//   - Factory (interface)     : IReportExporterFactory
//   - Concrete Factory        : ReportExporterFactory.Create("csv" | "pdf")
//   - Nơi dùng (Client)       : ReportService.ExportAsync -> ReportController.Export (nút "Xuất CSV/PDF" ở /Report)
// ============================================================================

/// <summary>Một định dạng xuất báo cáo. Thêm định dạng mới = thêm class + 1 nhánh trong factory.</summary>
public interface IReportExporter
{
    // Tên định dạng ("csv"/"pdf").
    string Format { get; }
    // MIME type trả về trình duyệt (text/csv, application/pdf).
    string ContentType { get; }
    // Đuôi file khi tải về (.csv/.pdf).
    string FileExtension { get; }

    // Chuyển bảng báo cáo thành nội dung file.
    byte[] Export(ReportTable table);
}
