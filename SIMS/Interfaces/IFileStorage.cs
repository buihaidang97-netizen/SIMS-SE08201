using SIMS.Models;

namespace SIMS.Interfaces;

// [INTERFACE LƯU TRỮ FILE] Cài đặt: SIMS/Services/LocalFileStorage.cs (lưu ổ đĩa); Unit Test dùng FakeFileStorage (lưu RAM).
// Nhờ interface, sau này đổi sang lưu cloud (Azure Blob, S3) chỉ cần viết class mới, không sửa Service.

/// <summary>Lưu file tải lên ngoài wwwroot; chỉ Controller có kiểm tra quyền mới trả file về trình duyệt.</summary>
public interface IFileStorage
{
    /// <summary>Lưu file vào thư mục con, trả đường dẫn tương đối (lưu vào cột *Path, ≤191 ký tự).</summary>
    Task<string> SaveAsync(string folder, UploadedFile file, CancellationToken cancellationToken = default);

    /// <summary>Mở file để đọc; null khi đường dẫn trống, không hợp lệ hoặc file không còn trên máy chủ.</summary>
    Stream? OpenRead(string? relativePath);

    // Xóa file (đường dẫn null/không hợp lệ thì bỏ qua).
    void Delete(string? relativePath);
}
