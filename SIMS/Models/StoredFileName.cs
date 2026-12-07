namespace SIMS.Models;

/// <summary>
/// Quy ước tên file đã lưu: "{thư mục}/{guid 32 ký tự}_{tên gốc}". Phần tên gốc dùng làm tên khi tải xuống.
/// </summary>
public static class StoredFileName
{
    public static string Display(string? path)
    {
        var name = Path.GetFileName(path ?? "");
        var separator = name.IndexOf('_');
        return separator == 32 && name.Length > 33 ? name[33..] : name;
    }

    public static string Extension(string? fileName) => Path.GetExtension(fileName ?? "").ToLowerInvariant();

    public static string ContentType(string? fileName) => Extension(fileName) switch
    {
        ".pdf" => "application/pdf",
        ".doc" => "application/msword",
        ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        ".ppt" => "application/vnd.ms-powerpoint",
        ".pptx" => "application/vnd.openxmlformats-officedocument.presentationml.presentation",
        ".xls" => "application/vnd.ms-excel",
        ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        ".zip" => "application/zip",
        ".txt" => "text/plain",
        _ => "application/octet-stream"
    };
}
