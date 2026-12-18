using QuestPDF.Infrastructure;

namespace SIMS.Services;

// [CẤU HÌNH THƯ VIỆN QuestPDF] gọi từ PdfReportExporter (xuất báo cáo PDF) và AnnotatedPdfBuilder (PDF bài đã chấm).
// Lazy<bool>: chỉ chạy đúng 1 lần, an toàn khi nhiều request cùng lúc (thread-safe).

/// <summary>Cấu hình QuestPDF một lần cho mọi chỗ tạo PDF (báo cáo, bài đã chấm).</summary>
public static class QuestPdfSetup
{
    private static readonly Lazy<bool> Configured = new(() =>
    {
        // Đồ án học tập thuộc diện miễn phí của giấy phép Community.
        QuestPDF.Settings.License = LicenseType.Community;
        // Dùng font cài sẵn trên máy (Arial/Segoe UI) để hiện được tiếng Việt có dấu.
        QuestPDF.Settings.UseSystemFonts = true;
        // Thiếu font thì dùng font thay thế, không ném lỗi.
        QuestPDF.Settings.ThrowOnMissingFontFamilies = false;
        return true;
    });

    // Truy cập .Value để kích hoạt cấu hình (lần đầu) - các lần sau không làm gì.
    public static void EnsureConfigured() => _ = Configured.Value;
}
