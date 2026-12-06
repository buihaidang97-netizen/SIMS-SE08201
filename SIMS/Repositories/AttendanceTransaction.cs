using System.Data.Common;
using Microsoft.EntityFrameworkCore.Storage;
using SIMS.Interfaces;
using SIMS.SimsDB;

namespace SIMS.Repositories;

internal sealed class AttendanceTransaction : IAttendanceTransaction
{
    private readonly SimsDbContext _dbContext;
    private readonly IDbContextTransaction _transaction;
    private readonly ILogger _logger;
    private bool _committed;
    private bool _disposed;

    public AttendanceTransaction(SimsDbContext dbContext, IDbContextTransaction transaction, ILogger logger)
    {
        _dbContext = dbContext;
        _transaction = transaction;
        _logger = logger;
    }

    public async Task CommitAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_committed) throw new InvalidOperationException("Giao dịch đã được commit.");
        try
        {
            await _transaction.CommitAsync(cancellationToken);
            _committed = true;
        }
        catch (DbException exception)
        {
            _logger.LogWarning(exception, "Commit điểm danh thất bại.");
            throw AttendanceRepository.TranslateException(exception);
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
                try
                {
                    // Cleanup không dùng token đã hủy; không che lỗi gốc nếu SQL đã tự rollback (deadlock).
                    await _transaction.RollbackAsync(CancellationToken.None);
                }
                catch (Exception exception) when (exception is DbException or InvalidOperationException)
                {
                    _logger.LogWarning(exception, "Rollback điểm danh đã kết thúc hoặc kết nối đã đóng.");
                }
                finally
                {
                    _dbContext.ChangeTracker.Clear();
                }
            }
        }
        finally
        {
            await _transaction.DisposeAsync();
        }
    }
}
