using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using SIMS.Models;
using SIMS.Services;

namespace SIMS.Patterns.Factory;

/// <summary>PDF khổ A4 ngang bằng QuestPDF; font hệ thống có dấu tiếng Việt (Arial/Segoe UI) được thử trước.</summary>
public sealed class PdfReportExporter : IReportExporter
{
    private const string Ink = "#10241c";
    private const string Muted = "#7b8c83";
    private const string Line = "#e4ebe7";
    private const string HeaderFill = "#e7f6ef";

    static PdfReportExporter() => QuestPdfSetup.EnsureConfigured();

    public string Format => ReportExporterFactory.Pdf;
    public string ContentType => "application/pdf";
    public string FileExtension => ".pdf";

    public byte[] Export(ReportTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        return Document.Create(document => document.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(28);
            page.DefaultTextStyle(style => style.FontSize(9).FontColor(Ink).FontFamily("Arial", "Segoe UI", "Lato"));

            page.Header().PaddingBottom(10).Column(column =>
            {
                column.Item().Text(table.Title).FontSize(15).Bold().FontColor("#0f3b2b");
                if (!string.IsNullOrWhiteSpace(table.Subtitle))
                    column.Item().Text(table.Subtitle).FontColor(Muted);
                column.Item().Text($"SIMS · Xuất lúc {table.GeneratedAt:dd/MM/yyyy HH:mm} · {table.Rows.Count} dòng").FontSize(8).FontColor(Muted);
            });

            page.Content().Table(grid =>
            {
                grid.ColumnsDefinition(columns =>
                {
                    foreach (var _ in table.Columns) columns.RelativeColumn();
                });

                grid.Header(header =>
                {
                    foreach (var column in table.Columns)
                        header.Cell().Background(HeaderFill).Padding(5).Text(column).Bold();
                });

                if (table.Rows.Count == 0)
                {
                    grid.Cell().ColumnSpan((uint)Math.Max(1, table.Columns.Count)).Padding(10).AlignCenter()
                        .Text("Không có dữ liệu phù hợp bộ lọc.").FontColor(Muted);
                }

                foreach (var row in table.Rows)
                foreach (var cell in row)
                    grid.Cell().BorderBottom(0.5f).BorderColor(Line).Padding(5).Text(cell);
            });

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
