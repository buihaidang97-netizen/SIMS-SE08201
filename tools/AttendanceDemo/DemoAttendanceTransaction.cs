using SIMS.Interfaces;

namespace SIMS.AttendanceDemo;

internal sealed class DemoAttendanceTransaction : IAttendanceTransaction
{
    private readonly Action _commit;
    private readonly Action _release;
    private bool _committed;
    private bool _disposed;

    public DemoAttendanceTransaction(Action commit, Action release)
    {
        _commit = commit;
        _release = release;
    }

    public Task CommitAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_committed) throw new InvalidOperationException("Transaction was already committed.");
        cancellationToken.ThrowIfCancellationRequested();
        _commit();
        _committed = true;
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        if (!_disposed)
        {
            _disposed = true;
            // Bỏ vùng ghi tạm nếu chưa commit, rồi mở khóa cho yêu cầu kế tiếp.
            _release();
        }
        return ValueTask.CompletedTask;
    }
}
