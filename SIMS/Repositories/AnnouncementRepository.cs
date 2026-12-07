using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;
namespace SIMS.Repositories;

public sealed class AnnouncementRepository(SimsDbContext db) : IAnnouncementRepository
{
    public async Task<IAnnouncementTransaction> BeginAsync(CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction != null || System.Transactions.Transaction.Current != null || db.ChangeTracker.HasChanges())
            throw new InvalidOperationException("Gửi thông báo cần giao dịch riêng sau khi các thay đổi khác đã hoàn tất.");
        var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        try
        {
            using var command = db.Database.GetDbConnection().CreateCommand();
            command.Transaction = transaction.GetDbTransaction();
            command.CommandText = "DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource=N'SIMS:ManualAnnouncements',@LockMode='Exclusive',@LockOwner='Transaction',@LockTimeout=10000; IF @r<0 THROW 51050,N'Announcement lock unavailable',1;";
            await command.ExecuteNonQueryAsync(cancellationToken);
            return new AnnouncementTransaction(db, transaction);
        }
        catch { await transaction.DisposeAsync(); throw; }
    }
    public Task<AnnouncementActorDto?> GetActorAsync(int actor, CancellationToken cancellationToken)
        => db.Users.AsNoTracking().Where(item => item.UserId == actor)
            .Select(item => new AnnouncementActorDto(item.UserId, item.Role, item.FullName)).SingleOrDefaultAsync(cancellationToken);
    public async Task<IReadOnlyList<AnnouncementOptionDto>> GetClassesAsync(int? teacher, CancellationToken cancellationToken)
        => await db.ClassRooms.AsNoTracking().Where(item => teacher == null || item.TeacherId == teacher)
            .OrderBy(item => item.Code).Select(item => new AnnouncementOptionDto(item.ClassId, item.Code)).ToListAsync(cancellationToken);
    public async Task<IReadOnlyList<AnnouncementOptionDto>> GetMajorsAsync(CancellationToken cancellationToken)
        => await db.Majors.AsNoTracking().OrderBy(item => item.Name).Select(item => new AnnouncementOptionDto(item.MajorId, item.Name)).ToListAsync(cancellationToken);
    public async Task<IReadOnlyList<NotificationRecipientCandidateDto>> GetCandidatesAsync(string audience, int? target, CancellationToken cancellationToken)
    {
        if (audience == "Class") return await (from enrollment in db.Enrollments.AsNoTracking()
                                               join user in db.Users.AsNoTracking() on enrollment.UserId equals user.UserId
                                               where enrollment.ClassId == target
                                               select new NotificationRecipientCandidateDto(user.UserId, user.Role, enrollment.Status)).ToListAsync(cancellationToken);
        return await db.Users.AsNoTracking().Where(item => audience != "Major" || item.MajorId == target)
            .Select(item => new NotificationRecipientCandidateDto(item.UserId, item.Role, "")).ToListAsync(cancellationToken);
    }
    public Task<Announcement?> FindAsync(Guid id, CancellationToken cancellationToken)
        => db.Announcements.AsNoTracking().SingleOrDefaultAsync(item => item.AnnouncementId == id, cancellationToken);
    public async Task AddAsync(Announcement announcement, IReadOnlyList<int> studentIds, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction == null) throw new InvalidOperationException("Thiếu giao dịch gửi thông báo.");
        db.Announcements.Add(announcement);
        db.AnnouncementRecipients.AddRange(studentIds.Select(id => new AnnouncementRecipient { AnnouncementId = announcement.AnnouncementId, StudentId = id }));
        await db.SaveChangesAsync(cancellationToken);
    }
    public async Task DeleteAsync(Guid id, DateTimeOffset now, CancellationToken cancellationToken)
        => _ = await db.Announcements.Where(item => item.AnnouncementId == id && item.DeletedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.DeletedAt, (DateTimeOffset?)now), cancellationToken);
    public async Task<AnnouncementSentPageDto> GetSentAsync(int actor, int page, string search, string audience, CancellationToken cancellationToken)
    {
        var query = db.Announcements.AsNoTracking().Where(item => item.SenderId == actor && item.DeletedAt == null);
        if (search.Length > 0)
            query = query.Where(item => EF.Functions.Collate(item.Title, "Vietnamese_100_CI_AS").Contains(search)
                || EF.Functions.Collate(item.AudienceLabel, "Vietnamese_100_CI_AS").Contains(search));
        if (audience.Length > 0) query = query.Where(item => item.Audience == audience);
        var total = await query.CountAsync(cancellationToken);
        var currentPage = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(total / 20d)));
        var items = await query
            .OrderByDescending(item => item.CreatedAt).ThenByDescending(item => item.AnnouncementId)
            .Skip((currentPage - 1) * 20).Take(20).Select(item => new AnnouncementSentDto(item.AnnouncementId, item.Title, item.Body, item.AudienceLabel, item.CreatedAt,
                db.AnnouncementRecipients.Count(recipient => recipient.AnnouncementId == item.AnnouncementId),
                db.AnnouncementRecipients.Count(recipient => recipient.AnnouncementId == item.AnnouncementId && recipient.ReadAt != null))).ToListAsync(cancellationToken);
        return new(items, total, currentPage);
    }
}
