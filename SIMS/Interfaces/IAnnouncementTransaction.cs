namespace SIMS.Interfaces;

public interface IAnnouncementTransaction : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}
