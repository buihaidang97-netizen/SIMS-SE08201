using SIMS.Models;

namespace SIMS.Services;

/// <summary>Quy tắc loại và dung lượng file của module bài tập; trả câu lỗi tiếng Việt hoặc null khi hợp lệ.</summary>
public static class CourseworkFileRules
{
    public const long EssayMaxBytes = 5 * 1024 * 1024;
    public const long AttachmentMaxBytes = 10 * 1024 * 1024;
    public const long MaterialMaxBytes = 20 * 1024 * 1024;

    public static readonly string[] EssayExtensions = { ".pdf" };
    public static readonly string[] AttachmentExtensions = { ".pdf", ".doc", ".docx", ".zip" };
    public static readonly string[] MaterialExtensions = { ".pdf", ".doc", ".docx", ".ppt", ".pptx", ".xls", ".xlsx", ".zip", ".txt" };

    public static string? Validate(UploadedFile? file, string[] extensions, long maxBytes)
    {
        if (file == null || file.Length == 0) return "Chưa chọn file hoặc file rỗng.";
        if (file.Length > maxBytes) return $"File vượt quá {maxBytes / 1024 / 1024} MB.";

        var extension = StoredFileName.Extension(file.FileName);
        if (!extensions.Contains(extension))
            return $"Chỉ nhận file {string.Join(", ", extensions.Select(e => e.TrimStart('.').ToUpperInvariant()))}.";

        if (extension == ".pdf" && !LooksLikePdf(file.Content))
            return "File không đúng định dạng PDF.";
        return null;
    }

    // Đọc 5 byte đầu "%PDF-" để chặn file đổi đuôi; trả con trỏ về đầu cho lần lưu sau.
    private static bool LooksLikePdf(Stream content)
    {
        if (!content.CanSeek) return true;
        var header = new byte[5];
        var read = content.Read(header, 0, header.Length);
        content.Position = 0;
        return read == 5 && header is [(byte)'%', (byte)'P', (byte)'D', (byte)'F', (byte)'-'];
    }
}
