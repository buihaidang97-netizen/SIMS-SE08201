using QuestPDF.Fluent;
using SIMS.Interfaces;

namespace SIMS.Services;

/// <summary>Mỗi ảnh là một trang PDF rộng 595pt (A4), chiều cao theo tỉ lệ ảnh nên không bị méo hay cắt.</summary>
public sealed class AnnotatedPdfBuilder : IAnnotatedPdfBuilder
{
    private const float PageWidth = 595;

    static AnnotatedPdfBuilder() => QuestPdfSetup.EnsureConfigured();

    public byte[] Build(IReadOnlyList<byte[]> pageImages)
    {
        if (pageImages == null || pageImages.Count == 0)
            throw new ArgumentException("Cần ít nhất một trang để tạo bài đã chấm.", nameof(pageImages));

        return Document.Create(document =>
        {
            foreach (var image in pageImages)
            {
                document.Page(page =>
                {
                    page.ContinuousSize(PageWidth);
                    page.Margin(0);
                    page.Content().Image(image).FitWidth();
                });
            }
        }).GeneratePdf();
    }
}
