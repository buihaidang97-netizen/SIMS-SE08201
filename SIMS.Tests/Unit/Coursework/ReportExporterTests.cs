using System.Text;
using SIMS.Models;
using SIMS.Patterns.Factory;

namespace SIMS.Tests.Unit.Coursework;

public sealed class ReportExporterTests
{
    private static readonly ReportTable Table = new("Báo cáo điểm số", "bao-cao", ["Sinh viên", "Ghi chú", "Điểm"],
    [
        ["Nguyễn Văn An", "Có dấu phẩy, và \"ngoặc\"", "7,5"],
        ["=HYPERLINK(\"x\")", "-5", "-cmd"]
    ], new DateTime(2026, 12, 1, 10, 0, 0), "Toàn bộ thời gian");

    [Theory]
    [InlineData("csv", typeof(CsvReportExporter))]
    [InlineData(" PDF ", typeof(PdfReportExporter))]
    public void Factory_CreatesExporterByFormat(string format, Type expected)
    {
        Assert.IsType(expected, new ReportExporterFactory().Create(format));
    }

    [Theory]
    [InlineData("xlsx")]
    [InlineData("")]
    [InlineData(null)]
    public void Factory_UnknownFormat_ThrowsNotSupported(string? format)
    {
        Assert.Throws<NotSupportedException>(() => new ReportExporterFactory().Create(format));
    }

    [Fact]
    public void Csv_HasBomQuotesFieldsAndNeutralisesFormulas()
    {
        var bytes = new CsvReportExporter().Export(Table);

        Assert.Equal(new byte[] { 0xEF, 0xBB, 0xBF }, bytes.Take(3).ToArray());
        var lines = Encoding.UTF8.GetString(bytes, 3, bytes.Length - 3).Split("\r\n");
        Assert.Equal("Sinh viên,Ghi chú,Điểm", lines[0]);
        Assert.Equal("Nguyễn Văn An,\"Có dấu phẩy, và \"\"ngoặc\"\"\",\"7,5\"", lines[1]);
        Assert.StartsWith("\"'=HYPERLINK", lines[2]);
        Assert.Contains(",-5,", lines[2]);
        Assert.EndsWith("'-cmd", lines[2]);
    }

    [Fact]
    public void Pdf_ProducesPdfDocument()
    {
        var bytes = new PdfReportExporter().Export(Table);

        Assert.True(bytes.Length > 500);
        Assert.Equal("%PDF-", Encoding.ASCII.GetString(bytes, 0, 5));
    }
}
