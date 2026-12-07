using QuestPDF.Infrastructure;

namespace SIMS.Services;

/// <summary>Cấu hình QuestPDF một lần cho mọi chỗ tạo PDF (báo cáo, bài đã chấm).</summary>
public static class QuestPdfSetup
{
    private static readonly Lazy<bool> Configured = new(() =>
    {
        // Đồ án học tập thuộc diện miễn phí của giấy phép Community.
        QuestPDF.Settings.License = LicenseType.Community;
        QuestPDF.Settings.UseSystemFonts = true;
        QuestPDF.Settings.ThrowOnMissingFontFamilies = false;
        return true;
    });

    public static void EnsureConfigured() => _ = Configured.Value;
}
