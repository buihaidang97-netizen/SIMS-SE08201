using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SIMS.SimsDB;

namespace SIMS.Tests.Helpers;

/// <summary>Mỗi instance là một database RAM riêng; các context tạo từ cùng instance dùng chung dữ liệu đã lưu.</summary>
internal sealed class InMemoryTestDatabase : IDisposable, IAsyncDisposable
{
    private readonly DbContextOptions<SimsDbContext> _options;
    private bool _disposed;

    public InMemoryTestDatabase()
    {
        // Không đọc appsettings/connection string và không nhận tên database của ứng dụng.
        _options = new DbContextOptionsBuilder<SimsDbContext>()
            .UseInMemoryDatabase($"SIMS_InMemoryTests_{Guid.NewGuid():N}", new InMemoryDatabaseRoot())
            .Options;
    }

    public SimsDbContext CreateContext()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return new SimsDbContext(_options);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        using var cleanup = new SimsDbContext(_options);
        cleanup.Database.EnsureDeleted(); // Provider cố định InMemory; chỉ dọn RAM của instance này.
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        await using var cleanup = new SimsDbContext(_options);
        await cleanup.Database.EnsureDeletedAsync();
    }
}
