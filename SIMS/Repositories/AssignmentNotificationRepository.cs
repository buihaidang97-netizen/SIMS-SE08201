using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SIMS.Exceptions;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

public sealed class AssignmentNotificationRepository : IAssignmentNotificationRepository
{
    private readonly SimsDbContext _dbContext;
    private readonly ILogger<AssignmentNotificationRepository> _logger;

    public AssignmentNotificationRepository(SimsDbContext dbContext, ILogger<AssignmentNotificationRepository> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public bool HasPendingUnitOfWork => _dbContext.Database.CurrentTransaction != null
        || System.Transactions.Transaction.Current != null || _dbContext.ChangeTracker.HasChanges();

    public Task<INotificationEventTransaction> BeginPreparationAsync(CancellationToken cancellationToken = default)
    {
        if (HasPendingUnitOfWork) throw new InvalidOperationException("Cần hoàn tất giao dịch và các thay đổi bài tập trước khi phát sự kiện.");
        return ExecuteAsync<INotificationEventTransaction>(async () => new NotificationEventTransaction(_dbContext,
            await _dbContext.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancellationToken), _logger));
    }

    public Task<string?> GetUserRoleAsync(int userId, CancellationToken cancellationToken = default)
        => ExecuteAsync(() => _dbContext.Users.AsNoTracking().Where(user => user.UserId == userId)
            .Select(user => user.Role).SingleOrDefaultAsync(cancellationToken));

    public Task<AssignmentNotificationSourceDto?> GetAssignmentAsync(int assignmentId, CancellationToken cancellationToken = default)
        => ExecuteAsync(() => (from assignment in _dbContext.Assignments.AsNoTracking()
                               join room in _dbContext.ClassRooms.AsNoTracking() on assignment.ClassId equals room.ClassId
                               where assignment.AssignmentId == assignmentId
                               select new AssignmentNotificationSourceDto(assignment.AssignmentId, assignment.ClassId,
                                   room.TeacherId, assignment.Title, assignment.Deadline)).SingleOrDefaultAsync(cancellationToken));

    public Task<AssignmentNotificationEventDto?> GetEventAsync(int assignmentId, CancellationToken cancellationToken = default)
        => ExecuteAsync(async () =>
        {
            var row = await _dbContext.AssignmentNotificationEvents.AsNoTracking()
                .SingleOrDefaultAsync(item => item.AssignmentId == assignmentId, cancellationToken);
            if (row == null) return null;
            var recipients = await _dbContext.AssignmentNotificationRecipients.AsNoTracking()
                .Where(item => item.EventId == row.EventId).OrderBy(item => item.StudentId)
                .Select(item => item.StudentId).ToArrayAsync(cancellationToken);
            return new AssignmentNotificationEventDto(row.EventId, row.AssignmentId, row.ClassRoomId, row.Title,
                row.CreatedAt, row.DueAt, Array.AsReadOnly(recipients), row.PublishedAt);
        });

    public Task<IReadOnlyList<NotificationRecipientCandidateDto>> GetRecipientCandidatesAsync(int classRoomId, CancellationToken cancellationToken = default)
        => ExecuteAsync<IReadOnlyList<NotificationRecipientCandidateDto>>(async () => await (
            from enrollment in _dbContext.Enrollments.AsNoTracking()
            join user in _dbContext.Users.AsNoTracking() on enrollment.UserId equals user.UserId
            where enrollment.ClassId == classRoomId
            select new NotificationRecipientCandidateDto(user.UserId, user.Role, enrollment.Status)).ToListAsync(cancellationToken));

    public async Task AddEventAsync(AssignmentNotificationEventDto snapshot, CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction == null)
            throw new InvalidOperationException("Cần giao dịch khi lưu sự kiện và danh sách người nhận.");
        await ExecuteAsync(async () =>
        {
            _dbContext.AssignmentNotificationEvents.Add(new AssignmentNotificationEvent
            {
                EventId = snapshot.EventId,
                AssignmentId = snapshot.AssignmentId,
                ClassRoomId = snapshot.ClassRoomId,
                Title = snapshot.Title,
                CreatedAt = snapshot.CreatedAt.ToUniversalTime(),
                DueAt = snapshot.DueAt.ToUniversalTime()
            });
            _dbContext.AssignmentNotificationRecipients.AddRange(snapshot.StudentIds.Select(studentId =>
                new AssignmentNotificationRecipient { EventId = snapshot.EventId, StudentId = studentId }));
            return await _dbContext.SaveChangesAsync(cancellationToken);
        });
    }

    public async Task MarkPublishedAsync(Guid eventId, DateTimeOffset publishedAt, CancellationToken cancellationToken = default)
    {
        await ExecuteAsync(async () =>
        {
            var rows = _dbContext.AssignmentNotificationEvents.Where(item => item.EventId == eventId);
            var updated = await rows.Where(item => item.PublishedAt == null)
                .ExecuteUpdateAsync(set => set.SetProperty(item => item.PublishedAt, (DateTimeOffset?)publishedAt.ToUniversalTime()), cancellationToken);
            if (updated == 0 && !await rows.AnyAsync(cancellationToken))
                throw new NotificationStorageException(new InvalidOperationException("Không còn sự kiện cần xác nhận."));
            return updated;
        });
    }

    private async Task<T> ExecuteAsync<T>(Func<Task<T>> operation)
    {
        try { return await operation(); }
        catch (Exception exception) when (exception is DbException or DbUpdateException
            or InvalidOperationException { InnerException: DbException })
        {
            _logger.LogWarning(exception, "Thao tác dữ liệu tích hợp thông báo bài tập thất bại.");
            throw TranslateException(exception);
        }
    }

    internal static Exception TranslateException(Exception exception)
    {
        for (Exception? current = exception; current != null; current = current.InnerException)
            if (current is SqlException { Number: 2601 or 2627 or 1205 }) return new NotificationEventConcurrencyException(exception);
        return new NotificationStorageException(exception);
    }
}
