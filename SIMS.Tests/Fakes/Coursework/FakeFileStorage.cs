using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Tests.Fakes.Coursework;

public sealed class FakeFileStorage : IFileStorage
{
    public Dictionary<string, byte[]> Files { get; } = [];
    public List<string> Deleted { get; } = [];

    public async Task<string> SaveAsync(string folder, UploadedFile file, CancellationToken cancellationToken = default)
    {
        using var copy = new MemoryStream();
        await file.Content.CopyToAsync(copy, cancellationToken);
        var path = $"{folder}/{Guid.NewGuid():N}_{file.FileName}";
        Files[path] = copy.ToArray();
        return path;
    }

    public Stream? OpenRead(string? relativePath) =>
        relativePath != null && Files.TryGetValue(relativePath, out var bytes) ? new MemoryStream(bytes) : null;

    public void Delete(string? relativePath)
    {
        if (relativePath != null && Files.Remove(relativePath)) Deleted.Add(relativePath);
    }

    public static UploadedFile Pdf(string name = "bai-lam.pdf") => File(name, "%PDF-1.7 nội dung");

    public static UploadedFile File(string name, string content)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(content);
        return new UploadedFile(name, bytes.Length, new MemoryStream(bytes));
    }
}
