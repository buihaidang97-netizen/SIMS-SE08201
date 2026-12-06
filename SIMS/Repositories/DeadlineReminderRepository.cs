using System.Data;
using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SIMS.Exceptions;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Patterns.Observer;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

public sealed class DeadlineReminderRepository(SimsDbContext db, ILogger<DeadlineReminderRepository> logger) : IDeadlineReminderRepository
{
    public async Task<IDeadlineReminderTransaction?> TryBeginCycleAsync(CancellationToken cancellationToken = default)
    {
        if (db.Database.CurrentTransaction != null || System.Transactions.Transaction.Current != null || db.ChangeTracker.HasChanges())
            throw new InvalidOperationException("Lịch nhắc cần DbContext riêng, không có giao dịch/thay đổi đang chờ.");
        IDbContextTransaction? transaction = null;
        try
        {
            transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            using var command = db.Database.GetDbConnection().CreateCommand();
            command.Transaction = transaction.GetDbTransaction();
            command.CommandText = "DECLARE @result int; EXEC @result = sys.sp_getapplock @Resource=N'SIMS:DeadlineReminders:24h:2h', @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=0; SELECT @result;";
            if (Convert.ToInt32(await command.ExecuteScalarAsync(cancellationToken)) < 0)
            {
                await transaction.DisposeAsync();
                return null;
            }
            return new DeadlineReminderTransaction(db, transaction, logger);
        }
        catch (Exception exception)
        {
            if (transaction != null) await transaction.DisposeAsync();
            if (IsStorageFailure(exception)) throw StorageFailure(exception, logger);
            throw;
        }
    }

    public Task<IReadOnlyList<DeadlineReminderSourceDto>> GetSourcesAsync(CancellationToken cancellationToken = default)
        => ReadAsync<DeadlineReminderSourceDto>(async () => await (from source in db.AssignmentNotificationEvents.AsNoTracking()
                                                                   join assignment in db.Assignments.AsNoTracking() on source.AssignmentId equals assignment.AssignmentId
                                                                   select new DeadlineReminderSourceDto(source.EventId, source.CreatedAt, source.ClassRoomId,
                                                                       assignment.AssignmentId, assignment.ClassId, assignment.Title, assignment.Deadline))
            .ToListAsync(cancellationToken));

    public Task<IReadOnlyList<AssignmentDeadlineReminder>> GetJobsAsync(CancellationToken cancellationToken = default)
        => ReadAsync<AssignmentDeadlineReminder>(async () => await db.AssignmentDeadlineReminders.ToListAsync(cancellationToken));

    public Task<IReadOnlyList<NotificationRecipientCandidateDto>> GetRecipientCandidatesAsync(int classRoomId,
        CancellationToken cancellationToken = default)
        => ReadAsync<NotificationRecipientCandidateDto>(async () => await (from enrollment in db.Enrollments.AsNoTracking()
                                                                           join user in db.Users.AsNoTracking() on enrollment.UserId equals user.UserId
                                                                           where enrollment.ClassId == classRoomId
                                                                           select new NotificationRecipientCandidateDto(user.UserId, user.Role, enrollment.Status))
            .ToListAsync(cancellationToken));

    public void AddJob(AssignmentDeadlineReminder job) => db.AssignmentDeadlineReminders.Add(job);

    public void AddNotification(AssignmentNotification notification, DateTimeOffset createdAt)
        => db.StudentNotifications.Add(new StudentNotification
        {
            EventId = notification.EventId,
            AssignmentId = notification.AssignmentId,
            ClassRoomId = notification.ClassRoomId,
            StudentId = notification.StudentId,
            Kind = notification.Kind,
            Title = notification.Title,
            DueAt = notification.DueAt,
            CreatedAt = createdAt
        });

    private async Task<IReadOnlyList<T>> ReadAsync<T>(Func<Task<IReadOnlyList<T>>> read)
    {
        try { return await read(); }
        catch (Exception exception) when (IsStorageFailure(exception)) { throw StorageFailure(exception, logger); }
    }

    internal static bool IsStorageFailure(Exception exception)
        => exception is DbException or DbUpdateException or InvalidOperationException { InnerException: DbException };

    internal static NotificationStorageException StorageFailure(Exception exception, ILogger logger)
    {
        logger.LogWarning(exception, "Giao dịch lịch nhắc đã thất bại; giữ dữ liệu SQL để chu kỳ sau thử lại.");
        return new NotificationStorageException(exception);
    }
}
