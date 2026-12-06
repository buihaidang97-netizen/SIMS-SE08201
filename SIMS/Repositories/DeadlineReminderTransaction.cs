using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SIMS.Interfaces;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

internal sealed class DeadlineReminderTransaction(SimsDbContext db, IDbContextTransaction transaction, ILogger logger)
    : IDeadlineReminderTransaction
{
    private bool _committed;
    private bool _disposed;

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_committed) throw new InvalidOperationException("Chu kỳ nhắc hạn đã được commit.");
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            _committed = true;
        }
        catch (Exception exception) when (DeadlineReminderRepository.IsStorageFailure(exception))
        {
            throw DeadlineReminderRepository.StorageFailure(exception, logger);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            if (!_committed)
            {
                try { await transaction.RollbackAsync(CancellationToken.None); }
                catch (Exception exception) when (exception is DbException or InvalidOperationException)
                {
                    logger.LogWarning(exception, "Giao dịch lịch nhắc đã kết thúc hoặc kết nối đã đóng.");
                }
            }
        }
        finally
        {
            // Giữ nguyên tracking của module khác, kể cả sau khi lưu thành công.
            foreach (var entry in db.ChangeTracker.Entries().Where(item =>
                         item.Entity is AssignmentDeadlineReminder or StudentNotification).ToArray())
                entry.State = EntityState.Detached;
            await transaction.DisposeAsync();
        }
    }
}
