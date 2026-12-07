using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SIMS.Exceptions;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Patterns.Observer;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

public sealed class StudentNotificationRepository : IStudentNotificationRepository
{
    private readonly SimsDbContext _dbContext;
    private readonly ILogger<StudentNotificationRepository> _logger;

    public StudentNotificationRepository(SimsDbContext dbContext, ILogger<StudentNotificationRepository> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public Task<AssignmentNotification?> FindDeliveryAsync(Guid eventId, AssignmentNotificationKind kind, int studentId, CancellationToken cancellationToken = default)
        => ExecuteAsync(() => _dbContext.StudentNotifications.AsNoTracking()
            .Where(item => item.EventId == eventId && item.Kind == kind && item.StudentId == studentId)
            .Select(item => new AssignmentNotification(item.EventId, item.AssignmentId, item.ClassRoomId,
                item.StudentId, item.Kind, item.Title, item.DueAt)).SingleOrDefaultAsync(cancellationToken));

    public Task<NotificationDeliveryContextDto> GetDeliveryContextAsync(int assignmentId, int classRoomId, int studentId, CancellationToken cancellationToken = default)
        => ExecuteAsync(async () => new NotificationDeliveryContextDto(
            await _dbContext.Assignments.AsNoTracking().AnyAsync(item => item.AssignmentId == assignmentId && item.ClassId == classRoomId, cancellationToken),
            await GetUserRoleAsync(studentId, cancellationToken),
            await _dbContext.Enrollments.AsNoTracking().Where(item => item.ClassId == classRoomId && item.UserId == studentId)
                .Select(item => item.Status).SingleOrDefaultAsync(cancellationToken)));

    public Task<AssignmentNotification> InsertOrGetAsync(AssignmentNotification notification, DateTimeOffset createdAt, CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction != null)
            throw new InvalidOperationException("Chỉ lưu thông báo sau khi giao dịch bài tập đã commit.");

        return ExecuteAsync(async () =>
        {
            var entity = new StudentNotification
            {
                EventId = notification.EventId,
                AssignmentId = notification.AssignmentId,
                ClassRoomId = notification.ClassRoomId,
                StudentId = notification.StudentId,
                Kind = notification.Kind,
                Title = notification.Title,
                DueAt = notification.DueAt.ToUniversalTime(),
                CreatedAt = createdAt.ToUniversalTime()
            };
            _dbContext.StudentNotifications.Add(entity);
            try
            {
                await _dbContext.SaveChangesAsync(cancellationToken);
                return notification;
            }
            catch (DbUpdateException exception) when (exception.InnerException is SqlException { Number: 2601 or 2627 })
            {
                // Hai request có thể cùng chưa thấy khóa: unique index quyết định bản ghi thắng.
                // Chỉ bỏ entity vừa thêm, không reset ReadAt/CreatedAt hoặc tracking của module khác.
                _dbContext.Entry(entity).State = EntityState.Detached;
                return await FindDeliveryAsync(notification.EventId, notification.Kind, notification.StudentId, cancellationToken)
                    ?? throw new NotificationStorageException(exception);
            }
        });
    }

    public Task<string?> GetUserRoleAsync(int userId, CancellationToken cancellationToken = default)
        => ExecuteAsync(() => _dbContext.Users.AsNoTracking().Where(user => user.UserId == userId)
            .Select(user => user.Role).SingleOrDefaultAsync(cancellationToken));

    public Task<NotificationInboxDto> GetInboxAsync(int studentId, string search, string status, int page, int pageSize, CancellationToken cancellationToken = default)
        => ExecuteAsync(async () =>
        {
            var own = _dbContext.StudentNotifications.AsNoTracking().Where(item => item.StudentId == studentId);
            var manual = VisibleAnnouncements(studentId);
            var total = await own.CountAsync(cancellationToken) + await manual.CountAsync(cancellationToken);
            var unread = await own.CountAsync(item => item.ReadAt == null, cancellationToken) + await manual.CountAsync(item => item.ReadAt == null, cancellationToken);
            var filtered = own;
            var filteredManual = manual;
            if (status == "unread")
            {
                filtered = filtered.Where(item => item.ReadAt == null);
                filteredManual = filteredManual.Where(item => item.ReadAt == null);
            }
            else if (status == "read")
            {
                filtered = filtered.Where(item => item.ReadAt != null);
                filteredManual = filteredManual.Where(item => item.ReadAt != null);
            }
            if (search.Length > 0)
            {
                filtered = filtered.Where(item => EF.Functions.Collate(item.Title, "Vietnamese_100_CI_AS").Contains(search));
                filteredManual = filteredManual.Where(item => _dbContext.Announcements.Any(message => message.AnnouncementId == item.AnnouncementId
                    && EF.Functions.Collate(message.Title, "Vietnamese_100_CI_AS").Contains(search)));
            }
            var filteredCount = await filtered.CountAsync(cancellationToken) + await filteredManual.CountAsync(cancellationToken);
            var lastPage = Math.Max(1, (int)Math.Ceiling((double)filteredCount / pageSize));
            var currentPage = Math.Clamp(page, 1, lastPage);
            var items = await (from item in filtered
                               join room in _dbContext.ClassRooms.AsNoTracking() on item.ClassRoomId equals room.ClassId
                               orderby item.CreatedAt descending, item.NotificationId descending
                               select new StudentNotificationDto(item.NotificationId, item.Title, room.Code,
                                   item.Kind, item.DueAt, item.CreatedAt, item.ReadAt))
                .Take(currentPage * pageSize).ToListAsync(cancellationToken);
            var announcements = await (from recipient in filteredManual
                                       join message in _dbContext.Announcements.AsNoTracking() on recipient.AnnouncementId equals message.AnnouncementId
                                       orderby message.CreatedAt descending, message.AnnouncementId descending
                                       select new StudentNotificationDto(0, message.Title, message.AudienceLabel,
                                           AssignmentNotificationKind.ManualAnnouncement, null, message.CreatedAt, recipient.ReadAt,
                                           message.Body, message.SenderName, message.AnnouncementId))
                .Take(currentPage * pageSize).ToListAsync(cancellationToken);
            var combined = items.Concat(announcements).OrderByDescending(item => item.CreatedAt)
                .ThenByDescending(item => item.NotificationId).ThenByDescending(item => item.AnnouncementId)
                .Skip((currentPage - 1) * pageSize).Take(pageSize).ToArray();
            return new NotificationInboxDto(combined, total, unread, filteredCount, status == "unread", currentPage, pageSize)
            {
                Search = search,
                Status = status
            };
        });

    private IQueryable<StudentNotification> OwnNotifications(int studentId)
        => _dbContext.StudentNotifications.Where(item => item.StudentId == studentId
            && _dbContext.Users.Any(user => user.UserId == studentId
                && EF.Functions.Collate(user.Role, "Latin1_General_100_BIN2") == Roles.Student));

    public Task<bool> MarkReadAsync(int studentId, long notificationId, DateTimeOffset readAt, CancellationToken cancellationToken = default)
        => ExecuteAsync(async () =>
        {
            var own = OwnNotifications(studentId).Where(item => item.NotificationId == notificationId);
            var updated = await own.Where(item => item.ReadAt == null)
                .ExecuteUpdateAsync(set => set.SetProperty(item => item.ReadAt, (DateTimeOffset?)readAt.ToUniversalTime()), cancellationToken);
            return updated > 0 || await own.AnyAsync(cancellationToken);
        });

    private IQueryable<AnnouncementRecipient> VisibleAnnouncements(int studentId)
        => _dbContext.AnnouncementRecipients.Where(item => item.StudentId == studentId
            && _dbContext.Announcements.Any(message => message.AnnouncementId == item.AnnouncementId && message.DeletedAt == null)
            && _dbContext.Users.Any(user => user.UserId == studentId && EF.Functions.Collate(user.Role, "Latin1_General_100_BIN2") == Roles.Student));

    public Task<bool> MarkAnnouncementReadAsync(int studentId, Guid announcementId, DateTimeOffset readAt, CancellationToken cancellationToken = default)
        => ExecuteAsync(async () =>
        {
            var own = VisibleAnnouncements(studentId).Where(item => item.AnnouncementId == announcementId);
            var updated = await own.Where(item => item.ReadAt == null)
                .ExecuteUpdateAsync(set => set.SetProperty(item => item.ReadAt, (DateTimeOffset?)readAt.ToUniversalTime()), cancellationToken);
            return updated > 0 || await own.AnyAsync(cancellationToken);
        });

    public Task<int> MarkAllReadAsync(int studentId, DateTimeOffset readAt, CancellationToken cancellationToken = default)
        => ExecuteAsync(async () =>
        {
            await using var transaction = await _dbContext.Database.BeginTransactionAsync(cancellationToken);
            var updated = await OwnNotifications(studentId).Where(item => item.ReadAt == null)
                .ExecuteUpdateAsync(set => set.SetProperty(item => item.ReadAt, (DateTimeOffset?)readAt.ToUniversalTime()), cancellationToken);
            updated += await VisibleAnnouncements(studentId).Where(item => item.ReadAt == null)
                .ExecuteUpdateAsync(set => set.SetProperty(item => item.ReadAt, (DateTimeOffset?)readAt.ToUniversalTime()), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return updated;
        });

    private async Task<T> ExecuteAsync<T>(Func<Task<T>> operation)
    {
        try { return await operation(); }
        catch (Exception exception) when (exception is DbException or DbUpdateException
            or InvalidOperationException { InnerException: DbException })
        {
            _logger.LogWarning(exception, "Thao tác dữ liệu thông báo thất bại.");
            throw new NotificationStorageException(exception);
        }
    }
}
