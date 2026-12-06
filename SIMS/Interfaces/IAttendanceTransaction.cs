namespace SIMS.Interfaces;

public interface IAttendanceTransaction : IAsyncDisposable
{
    /// <summary>Commit toàn bộ lần lưu; DisposeAsync phải rollback nếu chưa commit thành công.</summary>
    Task CommitAsync(CancellationToken cancellationToken = default);
}
