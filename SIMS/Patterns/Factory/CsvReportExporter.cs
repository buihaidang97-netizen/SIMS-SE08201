using System.Text;
using SIMS.Models;

namespace SIMS.Patterns.Factory;

// ============================================================================
// [FACTORY PATTERN - SẢN PHẨM CỤ THỂ #1: XUẤT CSV]
// Vai trò: "Concrete Product" - cài đặt IReportExporter. Được ReportExporterFactory.Create("csv") tạo ra.
// Điểm cần nói khi vấn đáp:
//   - UTF-8 CÓ BOM (3 byte EF BB BF ở đầu) -> Excel mở hiển thị đúng tiếng Việt.
//   - Chuẩn RFC 4180: ô có dấu phẩy / ngoặc kép / xuống dòng thì bọc trong "..." và nhân đôi dấu ".
//   - CHỐNG CSV INJECTION: ô bắt đầu bằng = + @ ... được thêm dấu ' để Excel không chạy như công thức.
// ============================================================================

/// <summary>
/// CSV theo RFC 4180, UTF-8 có BOM để Excel đọc đúng tiếng Việt.
/// Ô bắt đầu bằng = + @ (hoặc - không phải số) được thêm dấu ' để Excel không chạy như công thức.
/// </summary>
public sealed class CsvReportExporter : IReportExporter
{
    // Thông tin định dạng: "csv", MIME type, đuôi file.
    public string Format => ReportExporterFactory.Csv;
    public string ContentType => "text/csv";
    public string FileExtension => ".csv";

    // Đổi bảng báo cáo (tiêu đề cột + các dòng) thành mảng byte của file CSV.
    public byte[] Export(ReportTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var builder = new StringBuilder();
        // Dòng đầu: tên cột.
        AppendLine(builder, table.Columns);
        // Các dòng dữ liệu.
        foreach (var row in table.Rows)
            AppendLine(builder, row);

        // BOM UTF-8 + nội dung -> ghép thành 1 mảng byte (cú pháp spread [.. a, .. b]).
        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(builder.ToString());
        return [.. preamble, .. body];
    }

    // Ghi 1 dòng: các ô cách nhau dấu phẩy, kết thúc bằng CRLF (theo RFC 4180).
    private static void AppendLine(StringBuilder builder, IReadOnlyList<string> cells)
    {
        builder.Append(string.Join(',', cells.Select(Escape)));
        builder.Append("\r\n");
    }

    // Xử lý 1 ô: chống công thức Excel + bọc ngoặc kép khi cần.
    private static string Escape(string? value)
    {
        var cell = value ?? "";
        // Ô nguy hiểm (bắt đầu = + @ ...) -> thêm ' ở đầu để Excel coi là chữ.
        if (cell.Length > 0 && IsFormulaStart(cell))
            cell = "'" + cell;
        // Có , " CR LF hoặc khoảng trắng 2 đầu -> phải bọc "..." và đổi " thành "".
        var needsQuotes = cell.IndexOfAny([',', '"', '\r', '\n']) >= 0 || cell != cell.Trim();
        return needsQuotes ? "\"" + cell.Replace("\"", "\"\"") + "\"" : cell;
    }

    // Ký tự đầu có thể khiến Excel hiểu là công thức. Dấu "-" chỉ nguy hiểm khi không phải số âm (vd "-5" vẫn giữ nguyên).
    private static bool IsFormulaStart(string cell) => cell[0] switch
    {
        '=' or '+' or '@' or '\t' or '\r' => true,
        '-' => !double.TryParse(cell, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _),
        _ => false
    };
}
