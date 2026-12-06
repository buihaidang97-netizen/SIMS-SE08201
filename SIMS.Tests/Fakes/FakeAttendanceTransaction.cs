using SIMS.Interfaces;

namespace SIMS.Tests.Fakes;

internal sealed class FakeAttendanceTransaction : IAttendanceTransaction
{
    private readonly Action _commit;
    private readonly Action<bool> _dispose;
    private bool _committed;

    public FakeAttendanceTransaction(Action commit, Action<bool> dispose)
    {
        _commit = commit;
        _dispose = dispose;
    }

    public Task CommitAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _commit();
        _committed = true;
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync()
    {
        _dispose(_committed);
        return ValueTask.CompletedTask;
    }
}
