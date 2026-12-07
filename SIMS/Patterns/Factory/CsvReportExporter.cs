using System.Text;
using SIMS.Models;

namespace SIMS.Patterns.Factory;

/// <summary>
/// CSV theo RFC 4180, UTF-8 có BOM để Excel đọc đúng tiếng Việt.
/// Ô bắt đầu bằng = + @ (hoặc - không phải số) được thêm dấu ' để Excel không chạy như công thức.
/// </summary>
public sealed class CsvReportExporter : IReportExporter
{
    public string Format => ReportExporterFactory.Csv;
    public string ContentType => "text/csv";
    public string FileExtension => ".csv";

    public byte[] Export(ReportTable table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var builder = new StringBuilder();
        AppendLine(builder, table.Columns);
        foreach (var row in table.Rows)
            AppendLine(builder, row);

        var preamble = Encoding.UTF8.GetPreamble();
        var body = Encoding.UTF8.GetBytes(builder.ToString());
        return [.. preamble, .. body];
    }

    private static void AppendLine(StringBuilder builder, IReadOnlyList<string> cells)
    {
        builder.Append(string.Join(',', cells.Select(Escape)));
        builder.Append("\r\n");
    }

    private static string Escape(string? value)
    {
        var cell = value ?? "";
        if (cell.Length > 0 && IsFormulaStart(cell))
            cell = "'" + cell;
        var needsQuotes = cell.IndexOfAny([',', '"', '\r', '\n']) >= 0 || cell != cell.Trim();
        return needsQuotes ? "\"" + cell.Replace("\"", "\"\"") + "\"" : cell;
    }

    private static bool IsFormulaStart(string cell) => cell[0] switch
    {
        '=' or '+' or '@' or '\t' or '\r' => true,
        '-' => !double.TryParse(cell, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out _),
        _ => false
    };
}
