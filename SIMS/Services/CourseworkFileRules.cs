using SIMS.Models;

namespace SIMS.Services;

// ============================================================================
// [QUY TẮC KIỂM TRA FILE UPLOAD]  - dùng chung cho đề bài, bài nộp, học liệu.
//   Loại file          | Dung lượng tối đa | Đuôi cho phép
//   Bài nộp tự luận    | 5 MB              | .pdf
//   File đề bài        | 10 MB             | .pdf .doc .docx .zip
//   Học liệu           | 20 MB             | .pdf .doc .docx .ppt .pptx .xls .xlsx .zip .txt
// Riêng file .pdf còn kiểm tra 5 BYTE ĐẦU phải là "%PDF-" (magic bytes) -> chặn file .exe đổi đuôi thành .pdf.
// ============================================================================

/// <summary>Quy tắc loại và dung lượng file của module bài tập; trả câu lỗi tiếng Việt hoặc null khi hợp lệ.</summary>
public static class CourseworkFileRules
{
    // Giới hạn dung lượng (byte).
    public const long EssayMaxBytes = 5 * 1024 * 1024;
    public const long AttachmentMaxBytes = 10 * 1024 * 1024;
    public const long MaterialMaxBytes = 20 * 1024 * 1024;

    // Danh sách đuôi được phép (whitelist).
    public static readonly string[] EssayExtensions = { ".pdf" };
    public static readonly string[] AttachmentExtensions = { ".pdf", ".doc", ".docx", ".zip" };
    public static readonly string[] MaterialExtensions = { ".pdf", ".doc", ".docx", ".ppt", ".pptx", ".xls", ".xlsx", ".zip", ".txt" };

    // Trả null = hợp lệ; trả chuỗi = câu báo lỗi tiếng Việt.
    public static string? Validate(UploadedFile? file, string[] extensions, long maxBytes)
    {
        // 1. Bắt buộc có file và không rỗng.
        if (file == null || file.Length == 0) return "Chưa chọn file hoặc file rỗng.";
        // 2. Không vượt dung lượng.
        if (file.Length > maxBytes) return $"File vượt quá {maxBytes / 1024 / 1024} MB.";

        // 3. Đuôi file phải nằm trong whitelist.
        var extension = StoredFileName.Extension(file.FileName);
        if (!extensions.Contains(extension))
            return $"Chỉ nhận file {string.Join(", ", extensions.Select(e => e.TrimStart('.').ToUpperInvariant()))}.";

        // 4. File .pdf phải là PDF thật (kiểm tra nội dung chứ không chỉ tên).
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
        // Quay con trỏ về 0 để LocalFileStorage còn copy được toàn bộ file.
        content.Position = 0;
        // List pattern: so từng byte với '%','P','D','F','-'.
        return read == 5 && header is [(byte)'%', (byte)'P', (byte)'D', (byte)'F', (byte)'-'];
    }
}
