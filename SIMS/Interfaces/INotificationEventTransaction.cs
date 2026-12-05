namespace SIMS.Interfaces;

public interface INotificationEventTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken = default);
}
