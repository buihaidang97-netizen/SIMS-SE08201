namespace SIMS.Interfaces;

// [INTERFACE GHÉP PDF BÀI ĐÃ CHẤM] Cài đặt: SIMS/Services/AnnotatedPdfBuilder.cs (QuestPDF) ; dùng ở GradingService.GradeAsync.

/// <summary>Ghép các trang bài làm đã vẽ chấm (ảnh JPEG/PNG) thành một file PDF trả cho sinh viên.</summary>
public interface IAnnotatedPdfBuilder
{
    byte[] Build(IReadOnlyList<byte[]> pageImages);
}
