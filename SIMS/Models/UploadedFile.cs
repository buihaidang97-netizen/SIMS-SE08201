namespace SIMS.Models;

/// <summary>File tải lên, tách khỏi IFormFile để Service không phụ thuộc ASP.NET.</summary>
public sealed record UploadedFile(string FileName, long Length, Stream Content);
