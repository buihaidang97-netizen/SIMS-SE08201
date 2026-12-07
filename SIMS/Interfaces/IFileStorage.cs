using SIMS.Models;

namespace SIMS.Interfaces;

/// <summary>Lưu file tải lên ngoài wwwroot; chỉ Controller có kiểm tra quyền mới trả file về trình duyệt.</summary>
public interface IFileStorage
{
    /// <summary>Lưu file vào thư mục con, trả đường dẫn tương đối (lưu vào cột *Path, ≤191 ký tự).</summary>
    Task<string> SaveAsync(string folder, UploadedFile file, CancellationToken cancellationToken = default);

    /// <summary>Mở file để đọc; null khi đường dẫn trống, không hợp lệ hoặc file không còn trên máy chủ.</summary>
    Stream? OpenRead(string? relativePath);

    void Delete(string? relativePath);
}
