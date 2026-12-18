using System.Text.RegularExpressions;
using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Services;

// ============================================================================
// [LƯU TRỮ FILE TRÊN Ổ ĐĨA]  - cài đặt IFileStorage. Dùng cho: file đề bài, bài nộp PDF, bài đã vẽ chấm, học liệu.
// Thư mục gốc: {thư mục project}/App_Data/uploads/  (đã đưa vào .gitignore, KHÔNG nằm trong wwwroot
//   -> người ngoài không thể gõ URL tải trực tiếp, bắt buộc đi qua controller có kiểm tra quyền).
// Cấu trúc: uploads/assignments/, uploads/submissions/, uploads/graded/, uploads/materials/
// BẢO MẬT:
//   - Tên file lưu = GUID ngẫu nhiên + tên gốc đã làm sạch -> không trùng, không đoán được.
//   - Hàm Resolve chặn PATH TRAVERSAL (vd "../../appsettings.json") -> không đọc/xóa được file ngoài thư mục uploads.
// ============================================================================

/// <summary>Lưu file trong {ContentRoot}/App_Data/uploads, chặn đường dẫn thoát ra ngoài thư mục gốc.</summary>
public sealed partial class LocalFileStorage : IFileStorage
{
    // Tên file tối đa 100 ký tự (không tính GUID).
    private const int MaxNameLength = 100;
    // Đường dẫn tuyệt đối tới thư mục uploads.
    private readonly string _root;

    // Constructor dùng khi chạy web: lấy ContentRootPath của ứng dụng + "App_Data/uploads".
    public LocalFileStorage(IWebHostEnvironment environment) : this(Path.Combine(environment.ContentRootPath, "App_Data", "uploads"))
    {
    }

    // Constructor nhận thư mục bất kỳ (Unit Test dùng thư mục tạm).
    public LocalFileStorage(string root)
    {
        _root = Path.GetFullPath(root);
    }

    // ---------------- LƯU FILE ----------------
    // Trả về ĐƯỜNG DẪN TƯƠNG ĐỐI (vd "submissions/3f2a..._bai-lam.pdf") để lưu vào DB.
    public async Task<string> SaveAsync(string folder, UploadedFile file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        // Ghép: thư mục an toàn / GUID_tên-file-an-toàn.
        var relative = $"{SafeSegment(folder)}/{Guid.NewGuid():N}_{SafeFileName(file.FileName)}";
        var fullPath = Resolve(relative) ?? throw new InvalidOperationException("Đường dẫn lưu file không hợp lệ.");
        // Tạo thư mục nếu chưa có.
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        // FileMode.CreateNew: nếu file đã tồn tại thì báo lỗi, không ghi đè.
        await using var target = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write);
        await file.Content.CopyToAsync(target, cancellationToken);
        return relative;
    }

    // ---------------- MỞ FILE ĐỂ ĐỌC ----------------
    // Đường dẫn không hợp lệ hoặc file không còn -> null.
    public Stream? OpenRead(string? relativePath)
    {
        var fullPath = Resolve(relativePath);
        return fullPath != null && File.Exists(fullPath) ? File.OpenRead(fullPath) : null;
    }

    // ---------------- XÓA FILE ----------------
    // Nhận null cũng được (không làm gì) -> Service gọi thoải mái khi dọn file.
    public void Delete(string? relativePath)
    {
        var fullPath = Resolve(relativePath);
        if (fullPath != null && File.Exists(fullPath))
            File.Delete(fullPath);
    }

    // ---------------- CHỐNG PATH TRAVERSAL ----------------
    // Đổi đường dẫn tương đối -> tuyệt đối (GetFullPath tự xử lý "..").
    // Nếu kết quả KHÔNG nằm bên trong _root thì trả null (từ chối).
    private string? Resolve(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return null;
        var fullPath = Path.GetFullPath(Path.Combine(_root, relativePath.TrimStart('/', '\\')));
        return fullPath.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? fullPath : null;
    }

    // Tên thư mục: bỏ ký tự lạ, chữ thường.
    private static string SafeSegment(string folder) => Unsafe().Replace(folder, "").ToLowerInvariant();

    // Tên file an toàn: giữ đuôi, thay ký tự lạ bằng "-", rỗng thì đặt "tep", cắt bớt nếu quá dài.
    private static string SafeFileName(string fileName)
    {
        var extension = StoredFileName.Extension(fileName);
        var name = Unsafe().Replace(Path.GetFileNameWithoutExtension(fileName ?? ""), "-").Trim('-');
        if (name.Length == 0) name = "tep";
        var maxBase = MaxNameLength - extension.Length;
        return (name.Length > maxBase ? name[..maxBase] : name) + extension;
    }

    // Giữ chữ cái (kể cả tiếng Việt), số, gạch ngang, chấm; còn lại thay bằng '-'.
    [GeneratedRegex(@"[^\p{L}\p{N}\.\-]+")]
    private static partial Regex Unsafe();
}
