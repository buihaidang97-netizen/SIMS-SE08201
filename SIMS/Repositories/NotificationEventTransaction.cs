using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SIMS.Interfaces;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

internal sealed class NotificationEventTransaction : INotificationEventTransaction
{
    private readonly SimsDbContext _dbContext;
    private readonly IDbContextTransaction _transaction;
    private readonly ILogger _logger;
    private bool _committed;
    private bool _disposed;

    public NotificationEventTransaction(SimsDbContext dbContext, IDbContextTransaction transaction, ILogger logger)
    {
        _dbContext = dbContext;
        _transaction = transaction;
        _logger = logger;
    }

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_committed) throw new InvalidOperationException("Sự kiện đã được commit.");
        try
        {
            await _transaction.CommitAsync(cancellationToken);
            _committed = true;
        }
        catch (DbException exception) { throw AssignmentNotificationRepository.TranslateException(exception); }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        try
        {
            if (!_committed)
            {
                try { await _transaction.RollbackAsync(CancellationToken.None); }
                catch (Exception exception) when (exception is DbException or InvalidOperationException)
                {
                    _logger.LogWarning(exception, "Giao dịch chuẩn bị sự kiện đã kết thúc hoặc kết nối đã đóng.");
                }
                finally
                {
                    // Không xóa tracking của bài tập/tài khoản do module nguồn đang giữ.
                    foreach (var entry in _dbContext.ChangeTracker.Entries().Where(entry =>
                        entry.Entity is AssignmentNotificationEvent or AssignmentNotificationRecipient).ToArray())
                        entry.State = EntityState.Detached;
                }
            }
        }
        finally { await _transaction.DisposeAsync(); }
    }
}
