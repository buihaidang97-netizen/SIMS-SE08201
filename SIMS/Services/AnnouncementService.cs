using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;
namespace SIMS.Services;

public sealed class AnnouncementService(IAnnouncementRepository repository, TimeProvider clock, ILogger<AnnouncementService> logger) : IAnnouncementService
{
    /// <summary>Đọc lại vai trò hiện tại, chỉ cho giảng viên chọn lớp phụ trách; mỗi người xem thông báo đã gửi của mình.</summary>
    public Task<NotificationResult<AnnouncementsViewModel>> GetAsync(int actor, bool admin, int page = 1, CancellationToken cancellationToken = default)
        => GetAsync(actor, admin, page, null, null, cancellationToken);

    /// <summary>Tìm thông báo do chính người dùng gửi, kết hợp phạm vi và phân trang sau khi lọc.</summary>
    public Task<NotificationResult<AnnouncementsViewModel>> GetAsync(int actor, bool admin, int page, string? search, string? audience, CancellationToken cancellationToken = default)
        => ExecuteAsync<AnnouncementsViewModel>(async () =>
        {
            var user = await repository.GetActorAsync(actor, cancellationToken);
            if (user?.Role != (admin ? Roles.Admin : Roles.Teacher)) return new(NotificationResultCode.Forbidden);
            if (page < 1 || page > 100000) return new(NotificationResultCode.NotFound);
            search = (search ?? "").Trim();
            audience ??= "";
            if (search.Length > 100 || audience is not ("" or "School" or "Major" or "Class") || (!admin && audience is not ("" or "Class")))
                return new(NotificationResultCode.NotFound);
            var sent = await repository.GetSentAsync(actor, page, search, audience, cancellationToken);
            return new(NotificationResultCode.Success, new AnnouncementsViewModel
            {
                IsAdmin = admin,
                Page = sent.Page,
                HasNext = sent.Page * 20 < sent.TotalCount,
                Sent = sent.Items,
                TotalCount = sent.TotalCount,
                Search = search,
                Audience = audience,
                Form = new() { Audience = admin ? "School" : "Class" },
                Classes = await repository.GetClassesAsync(admin ? null : actor, cancellationToken),
                Majors = admin ? await repository.GetMajorsAsync(cancellationToken) : []
            });
        });
    /// <summary>Chốt người nhận từ SQL và lưu cùng thông báo; cùng RequestId/nội dung không gửi trùng.</summary>
    public Task<NotificationResult<int>> SendAsync(int actor, bool admin, AnnouncementFormViewModel form, CancellationToken cancellationToken = default)
        => ExecuteAsync<int>(async () =>
        {
            await using var transaction = await repository.BeginAsync(cancellationToken);
            var user = await repository.GetActorAsync(actor, cancellationToken);
            if (user?.Role != (admin ? Roles.Admin : Roles.Teacher)) return new(NotificationResultCode.Forbidden);
            var title = (form.Title ?? "").Trim(); var body = (form.Body ?? "").Trim();
            if (form.RequestId == Guid.Empty || title.Length is < 1 or > 500 || body.Length is < 1 or > 4000
                || form.Audience is not ("School" or "Major" or "Class") || (!admin && form.Audience != "Class")
                || (form.Audience != "School" && form.TargetId is not > 0) || (form.Audience == "School" && form.TargetId != null))
                return new(NotificationResultCode.NotFound);
            var classes = await repository.GetClassesAsync(admin ? null : actor, cancellationToken);
            string label = "Toàn trường";
            if (form.Audience == "Class")
            {
                var target = classes.SingleOrDefault(item => item.Id == form.TargetId);
                if (target == null) return new(NotificationResultCode.Forbidden);
                label = target.Label;
            }
            if (form.Audience == "Major")
            {
                var target = (await repository.GetMajorsAsync(cancellationToken)).SingleOrDefault(item => item.Id == form.TargetId);
                if (target == null) return new(NotificationResultCode.NotFound);
                label = target.Label;
            }
            var existing = await repository.FindAsync(form.RequestId, cancellationToken);
            if (existing != null)
            {
                if (existing.SenderId != actor) return new(NotificationResultCode.Forbidden);
                if (existing.DeletedAt != null || existing.Title != title || existing.Body != body || existing.Audience != form.Audience
                    || existing.ClassId != (form.Audience == "Class" ? form.TargetId : null) || existing.MajorId != (form.Audience == "Major" ? form.TargetId : null))
                    return new(NotificationResultCode.NotFound);
                return new(NotificationResultCode.Success, 0);
            }
            var candidates = await repository.GetCandidatesAsync(form.Audience, form.TargetId, cancellationToken);
            var recipients = candidates.Where(item => item.Role == Roles.Student && (form.Audience != "Class" || item.EnrollmentStatus == "Active"))
                .Select(item => item.StudentId).Distinct().Order().ToArray();
            if (recipients.Length == 0) return new(NotificationResultCode.NotFound);
            await repository.AddAsync(new Announcement
            {
                AnnouncementId = form.RequestId,
                SenderId = actor,
                SenderName = user.Name,
                Title = title,
                Body = body,
                Audience = form.Audience,
                AudienceLabel = label,
                ClassId = form.Audience == "Class" ? form.TargetId : null,
                MajorId = form.Audience == "Major" ? form.TargetId : null,
                CreatedAt = clock.GetUtcNow().ToUniversalTime()
            }, recipients, cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new(NotificationResultCode.Success, recipients.Length);
        });
    /// <summary>Admin thu hồi thông báo do mình gửi; giữ trạng thái đọc và lịch sử trong database.</summary>
    public Task<NotificationResult<bool>> DeleteAsync(int actor, Guid id, CancellationToken cancellationToken = default)
        => ExecuteAsync<bool>(async () =>
        {
            await using var transaction = await repository.BeginAsync(cancellationToken);
            if ((await repository.GetActorAsync(actor, cancellationToken))?.Role != Roles.Admin) return new(NotificationResultCode.Forbidden);
            var message = await repository.FindAsync(id, cancellationToken);
            if (message == null || message.SenderId != actor) return new(NotificationResultCode.NotFound);
            await repository.DeleteAsync(id, clock.GetUtcNow(), cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return new(NotificationResultCode.Success, true);
        });
    private async Task<NotificationResult<T>> ExecuteAsync<T>(Func<Task<NotificationResult<T>>> action)
    {
        try { return await action(); }
        catch (Exception exception) when (exception is DbException or DbUpdateException or InvalidOperationException { InnerException: DbException })
        {
            logger.LogWarning(exception, "Thao tác thông báo thủ công chưa hoàn tất.");
            return new(NotificationResultCode.Unavailable);
        }
    }
}
