namespace SIMS.Interfaces;

public interface IDeadlineReminderTransaction : IAsyncDisposable
{
    /// <summary>Lưu và commit cả lịch lẫn thông báo; dispose chưa commit phải rollback và dọn tracking của chu kỳ.</summary>
    Task CommitAsync(CancellationToken cancellationToken = default);
}
