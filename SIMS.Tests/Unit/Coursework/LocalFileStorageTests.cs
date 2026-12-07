using SIMS.Models;
using SIMS.Services;
using SIMS.Tests.Fakes.Coursework;

namespace SIMS.Tests.Unit.Coursework;

public sealed class LocalFileStorageTests : IDisposable
{
    // Root nằm trong thư mục tạm riêng để có file thật ở ngay bên ngoài root (thư mục cha).
    private readonly string _sandbox = Path.Combine(Path.GetTempPath(), "sims-storage-" + Guid.NewGuid().ToString("N"));
    private string Root => Path.Combine(_sandbox, "uploads");

    [Fact]
    public async Task Save_OpenAndDelete_RoundTripsUnderRoot_WithOriginalDownloadName()
    {
        var storage = new LocalFileStorage(Root);

        var path = await storage.SaveAsync("submissions", FakeFileStorage.File("../../Bài làm (cuối kỳ).pdf", "%PDF-1.7"));

        Assert.StartsWith("submissions/", path);
        Assert.DoesNotContain("..", path);
        Assert.EndsWith(".pdf", StoredFileName.Display(path));
        using (var stream = storage.OpenRead(path))
        {
            Assert.NotNull(stream);
            Assert.Equal("%PDF-1.7", await new StreamReader(stream).ReadToEndAsync());
        }

        storage.Delete(path);
        Assert.Null(storage.OpenRead(path));
    }

    [Theory]
    [InlineData("../outside.txt")]
    [InlineData("/uploads/materials/sub01.pdf")]
    [InlineData("C:/Windows/win.ini")]
    [InlineData(null)]
    public void OpenRead_OutsideRoot_ReturnsNull(string? path)
    {
        Directory.CreateDirectory(Root);
        File.WriteAllText(Path.Combine(_sandbox, "outside.txt"), "bí mật");

        Assert.Null(new LocalFileStorage(Root).OpenRead(path));
    }

    public void Dispose()
    {
        if (Directory.Exists(_sandbox)) Directory.Delete(_sandbox, recursive: true);
    }
}
