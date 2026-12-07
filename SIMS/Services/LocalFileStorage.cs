using System.Text.RegularExpressions;
using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Services;

/// <summary>Lưu file trong {ContentRoot}/App_Data/uploads, chặn đường dẫn thoát ra ngoài thư mục gốc.</summary>
public sealed partial class LocalFileStorage : IFileStorage
{
    private const int MaxNameLength = 100;
    private readonly string _root;

    public LocalFileStorage(IWebHostEnvironment environment) : this(Path.Combine(environment.ContentRootPath, "App_Data", "uploads"))
    {
    }

    public LocalFileStorage(string root)
    {
        _root = Path.GetFullPath(root);
    }

    public async Task<string> SaveAsync(string folder, UploadedFile file, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(file);
        var relative = $"{SafeSegment(folder)}/{Guid.NewGuid():N}_{SafeFileName(file.FileName)}";
        var fullPath = Resolve(relative) ?? throw new InvalidOperationException("Đường dẫn lưu file không hợp lệ.");
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using var target = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write);
        await file.Content.CopyToAsync(target, cancellationToken);
        return relative;
    }

    public Stream? OpenRead(string? relativePath)
    {
        var fullPath = Resolve(relativePath);
        return fullPath != null && File.Exists(fullPath) ? File.OpenRead(fullPath) : null;
    }

    public void Delete(string? relativePath)
    {
        var fullPath = Resolve(relativePath);
        if (fullPath != null && File.Exists(fullPath))
            File.Delete(fullPath);
    }

    private string? Resolve(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath)) return null;
        var fullPath = Path.GetFullPath(Path.Combine(_root, relativePath.TrimStart('/', '\\')));
        return fullPath.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? fullPath : null;
    }

    private static string SafeSegment(string folder) => Unsafe().Replace(folder, "").ToLowerInvariant();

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
