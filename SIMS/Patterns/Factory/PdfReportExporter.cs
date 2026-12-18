using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SIMS.Models;
using SIMS.Services;

namespace SIMS.Patterns.Factory;

// ============================================================================
// [FACTORY PATTERN - SẢN PHẨM CỤ THỂ #2: XUẤT PDF]
// Vai trò: "Concrete Product" - cài đặt IReportExporter. Được ReportExporterFactory.Create("pdf") tạo ra.
// Dùng thư viện QuestPDF (giấy phép Community) dựng PDF khổ A4 NGANG:
//   Header: tiêu đề báo cáo + mô tả bộ lọc + thời điểm xuất + số dòng
//   Content: bảng dữ liệu (dòng tiêu đề tô nền xanh nhạt)
//   Footer: "Trang x / y"
// ============================================================================

/// <summary>PDF khổ A4 ngang bằng QuestPDF; font hệ thống có dấu tiếng Việt (Arial/Segoe UI) được thử trước.</summary>
public sealed class PdfReportExporter : IReportExporter
{
    // Bảng màu dùng trong PDF.
    private const string Ink = "#10241c";
    private const string Muted = "#7b8c83";
    private const string Line = "#e4ebe7";
    private const string HeaderFill = "#e7f6ef";

    // Static constructor: chạy 1 lần duy nhất -> cấu hình giấy phép QuestPDF (xem QuestPdfSetup.cs).
    static PdfReportExporter() => QuestPdfSetup.EnsureConfigured();

    public string Format => ReportExporterFactory.Pdf;
    public string ContentType => "application/pdf";
    public string FileExtension => ".pdf";

    public byte[] Export(ReportTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        // Fluent API của QuestPDF: mô tả bố cục trang rồi GeneratePdf() trả về mảng byte.
        return Document.Create(document => document.Page(page =>
        {
            // Khổ A4 nằm ngang, lề 28pt, font 9 - thử Arial/Segoe UI trước để có dấu tiếng Việt.
            page.Size(PageSizes.A4.Landscape());
            page.Margin(28);
            page.DefaultTextStyle(style => style.FontSize(9).FontColor(Ink).FontFamily("Arial", "Segoe UI", "Lato"));

            // PHẦN ĐẦU TRANG: tiêu đề, mô tả bộ lọc, thời điểm xuất và số dòng.
            page.Header().PaddingBottom(10).Column(column =>
            {
                column.Item().Text(table.Title).FontSize(15).Bold().FontColor("#0f3b2b");
                if (!string.IsNullOrWhiteSpace(table.Subtitle))
                    column.Item().Text(table.Subtitle).FontColor(Muted);
                column.Item().Text($"SIMS · Xuất lúc {table.GeneratedAt:dd/MM/yyyy HH:mm} · {table.Rows.Count} dòng").FontSize(8).FontColor(Muted);
            });

            // PHẦN NỘI DUNG: bảng dữ liệu.
            page.Content().Table(grid =>
            {
                // Mỗi cột rộng bằng nhau (RelativeColumn).
                grid.ColumnsDefinition(columns =>
                {
                    foreach (var _ in table.Columns) columns.RelativeColumn();
                });

                // Dòng tiêu đề cột (lặp lại ở mỗi trang).
                grid.Header(header =>
                {
                    foreach (var column in table.Columns)
                        header.Cell().Background(HeaderFill).Padding(5).Text(column).Bold();
                });

                // Không có dữ liệu -> 1 ô gộp toàn bộ cột ghi "Không có dữ liệu".
                if (table.Rows.Count == 0)
                {
                    grid.Cell().ColumnSpan((uint)Math.Max(1, table.Columns.Count)).Padding(10).AlignCenter()
                        .Text("Không có dữ liệu phù hợp bộ lọc.").FontColor(Muted);
                }

                // Đổ từng ô dữ liệu theo dòng.
                foreach (var row in table.Rows)
                foreach (var cell in row)
                    grid.Cell().BorderBottom(0.5f).BorderColor(Line).Padding(5).Text(cell);
            });

            // PHẦN CHÂN TRANG: số trang "Trang x / y".
            page.Footer().AlignCenter().Text(text =>
            {
                text.DefaultTextStyle(style => style.FontSize(8).FontColor(Muted));
                text.Span("Trang ");
                text.CurrentPageNumber();
                text.Span(" / ");
                text.TotalPages();
            });
        })).GeneratePdf();
    }
}
