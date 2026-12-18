namespace SIMS.Models;

// [TIỆN ÍCH TÊN FILE ĐÃ LƯU] LocalFileStorage lưu file tên "GUID(32 ký tự)_tên-gốc".
//   Display    : bỏ phần GUID để hiện/tải về với tên gốc.
//   Extension  : lấy đuôi file (chữ thường).
//   ContentType: đuôi -> MIME type gửi cho trình duyệt khi tải.

/// <summary>
/// Quy ước tên file đã lưu: "{thư mục}/{guid 32 ký tự}_{tên gốc}". Phần tên gốc dùng làm tên khi tải xuống.
/// </summary>
public static class StoredFileName
{
    public static string Display(string? path)
    {
        var name = Path.GetFileName(path ?? "");
        // Dấu "_" ở vị trí 32 (ngay sau GUID) -> cắt bỏ 33 ký tự đầu.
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
