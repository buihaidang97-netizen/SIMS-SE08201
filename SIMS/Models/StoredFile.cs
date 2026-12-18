namespace SIMS.Models;

// [FILE ĐỂ TẢI VỀ] Stream nội dung + tên tải về + MIME type; CourseworkControllerBase.FileOrBack trả cho trình duyệt.
/// <summary>File đọc ra để tải xuống; người gọi chịu trách nhiệm dispose Content.</summary>
public sealed record StoredFile(Stream Content, string DownloadName, string ContentType);
