namespace SIMS.Models;

/// <summary>File đọc ra để tải xuống; người gọi chịu trách nhiệm dispose Content.</summary>
public sealed record StoredFile(Stream Content, string DownloadName, string ContentType);
