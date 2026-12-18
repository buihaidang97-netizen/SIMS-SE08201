namespace SIMS.Models;

// [FILE UPLOAD] Kiểu của mình thay cho IFormFile -> Service không phụ thuộc ASP.NET, Unit Test tạo dễ dàng.
// Tạo trong CourseworkControllerBase.WithUploadAsync.
/// <summary>File tải lên, tách khỏi IFormFile để Service không phụ thuộc ASP.NET.</summary>
public sealed record UploadedFile(string FileName, long Length, Stream Content);
