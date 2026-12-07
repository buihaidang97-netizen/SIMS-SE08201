namespace SIMS.Interfaces;

/// <summary>Ghép các trang bài làm đã vẽ chấm (ảnh JPEG/PNG) thành một file PDF trả cho sinh viên.</summary>
public interface IAnnotatedPdfBuilder
{
    byte[] Build(IReadOnlyList<byte[]> pageImages);
}
