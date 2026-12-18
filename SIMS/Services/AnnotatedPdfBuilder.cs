// dùng thư viện QuestPDF để tạo file PDF (Document, Page, Image...)
using QuestPDF.Fluent;
// dùng các interface (IAnnotatedPdfBuilder)
using SIMS.Interfaces;

// khai báo namespace service
namespace SIMS.Services;

// ============================================================================
// [GHÉP BÀI ĐÃ VẼ CHẤM THÀNH PDF]  - tính năng "vẽ chấm bài" của GV.
// Luồng: trang /Grading/Submission hiển thị PDF bằng pdf.js -> GV vẽ lên canvas (grading-canvas.js)
//   -> bấm Lưu điểm: mỗi trang (bài gốc + nét vẽ) được gửi lên dạng ẢNH JPEG
//   -> GradingService.GradeAsync kiểm tra ảnh -> gọi Build() ở file này ghép thành 1 file PDF
//   -> lưu vào uploads/graded/ và ghi đường dẫn vào Submission.GradedCanvasPath.
// Dùng thư viện QuestPDF.
// ============================================================================

/// <summary>Mỗi ảnh là một trang PDF rộng 595pt (A4), chiều cao theo tỉ lệ ảnh nên không bị méo hay cắt.</summary>
// sealed: không cho class khác kế thừa; cài đặt interface IAnnotatedPdfBuilder
public sealed class AnnotatedPdfBuilder : IAnnotatedPdfBuilder
{
    // 595pt = chiều rộng khổ A4.
    private const float PageWidth = 595;

    // Cấu hình QuestPDF 1 lần (giấy phép Community, font hệ thống).
    // static constructor: chạy 1 lần duy nhất trước khi class được dùng lần đầu
    static AnnotatedPdfBuilder() => QuestPdfSetup.EnsureConfigured();

    // Nhận danh sách ảnh (byte[]) -> trả về nội dung file PDF.
    public byte[] Build(IReadOnlyList<byte[]> pageImages)
    {
        // không có ảnh nào thì không tạo được PDF -> ném lỗi
        if (pageImages == null || pageImages.Count == 0)
            // báo lỗi tham số không hợp lệ
            throw new ArgumentException("Cần ít nhất một trang để tạo bài đã chấm.", nameof(pageImages));

        // tạo tài liệu PDF mới
        return Document.Create(document =>
        {
            // Mỗi ảnh = 1 trang PDF.
            foreach (var image in pageImages)
            {
                // thêm 1 trang vào tài liệu
                document.Page(page =>
                {
                    // ContinuousSize: rộng cố định 595pt, cao tự co giãn theo ảnh -> không méo, không cắt.
                    page.ContinuousSize(PageWidth);
                    // không chừa lề, ảnh phủ kín trang
                    page.Margin(0);
                    // nội dung trang là ảnh, co giãn cho vừa chiều rộng trang
                    page.Content().Image(image).FitWidth();
                });
            }
        // xuất tài liệu ra mảng byte (nội dung file PDF)
        }).GeneratePdf();
    }
}
