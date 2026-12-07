using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Tests.Unit.Classes;

/// <summary>Thay service thông báo của Ngọc: ghi lại lời gọi, trả kết quả cấu hình được hoặc ném lỗi.</summary>
internal sealed class FakeAnnouncementService : IAnnouncementService
{
    public NotificationResultCode NextCode { get; set; } = NotificationResultCode.Success;
    public bool Throw { get; set; }
    public int SendCalls { get; private set; }
    public int? LastActor { get; private set; }
    public bool? LastAdmin { get; private set; }
    public AnnouncementFormViewModel? LastForm { get; private set; }

    public Task<NotificationResult<int>> SendAsync(int actor, bool admin, AnnouncementFormViewModel form, CancellationToken cancellationToken = default)
    {
        SendCalls++;
        LastActor = actor;
        LastAdmin = admin;
        LastForm = form;
        if (Throw)
            throw new InvalidOperationException("Mất kết nối giả lập");
        return Task.FromResult(new NotificationResult<int>(NextCode, 1));
    }

    public Task<NotificationResult<AnnouncementsViewModel>> GetAsync(int actor, bool admin, int page = 1, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<NotificationResult<AnnouncementsViewModel>> GetAsync(int actor, bool admin, int page, string? search, string? audience, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<NotificationResult<bool>> DeleteAsync(int actor, Guid id, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();
}
