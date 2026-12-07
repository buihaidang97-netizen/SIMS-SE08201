using SIMS.Exceptions;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public sealed class StudentNotificationService : IStudentNotificationService
{
    private readonly IStudentNotificationRepository _repository;
    private readonly TimeProvider _timeProvider;

    public StudentNotificationService(IStudentNotificationRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    /// <summary>Chỉ sinh viên hiện tại được đọc hộp thư của mình; phân trang cố định 20 thông báo.</summary>
    public Task<NotificationResult<NotificationInboxDto>> GetInboxAsync(int actorUserId, bool unreadOnly, int page, CancellationToken cancellationToken = default)
        => GetInboxAsync(actorUserId, null, unreadOnly ? "unread" : "", page, cancellationToken);

    /// <summary>Tìm tiêu đề và lọc trạng thái trên hộp thư riêng; giữ số đếm toàn hộp thư khi phân trang kết quả.</summary>
    public Task<NotificationResult<NotificationInboxDto>> GetInboxAsync(int actorUserId, string? search, string? status, int page, CancellationToken cancellationToken = default)
        => ExecuteAsync<NotificationInboxDto>(actorUserId, async () =>
        {
            search = (search ?? "").Trim();
            status ??= "";
            if (search.Length > 100 || status is not ("" or "unread" or "read")) return new(NotificationResultCode.NotFound);
            return new(NotificationResultCode.Success,
                await _repository.GetInboxAsync(actorUserId, search, status, Math.Max(1, page), 20, cancellationToken));
        }, cancellationToken);

    /// <summary>Đánh dấu đúng thông báo của người đăng nhập; thao tác lặp không đổi thời điểm đã đọc.</summary>
    public Task<NotificationResult<bool>> MarkReadAsync(int actorUserId, long notificationId, CancellationToken cancellationToken = default)
        => ExecuteAsync<bool>(actorUserId, async () => notificationId > 0
            && await _repository.MarkReadAsync(actorUserId, notificationId, _timeProvider.GetUtcNow(), cancellationToken)
                ? new(NotificationResultCode.Success, true) : new(NotificationResultCode.NotFound), cancellationToken);

    /// <summary>Chỉ đánh dấu những thông báo còn chưa đọc của chính sinh viên hiện tại.</summary>
    public Task<NotificationResult<int>> MarkAllReadAsync(int actorUserId, CancellationToken cancellationToken = default)
        => ExecuteAsync<int>(actorUserId, async () => new(NotificationResultCode.Success,
            await _repository.MarkAllReadAsync(actorUserId, _timeProvider.GetUtcNow(), cancellationToken)), cancellationToken);

    /// <summary>Đọc thông báo thủ công của chính người nhận, không đổi ReadAt của mục đã đọc.</summary>
    public Task<NotificationResult<bool>> MarkAnnouncementReadAsync(int actorUserId, Guid announcementId, CancellationToken cancellationToken = default)
        => ExecuteAsync<bool>(actorUserId, async () => announcementId != Guid.Empty
            && await _repository.MarkAnnouncementReadAsync(actorUserId, announcementId, _timeProvider.GetUtcNow(), cancellationToken)
                ? new(NotificationResultCode.Success, true) : new(NotificationResultCode.NotFound), cancellationToken);

    private async Task<NotificationResult<T>> ExecuteAsync<T>(int actorUserId, Func<Task<NotificationResult<T>>> operation, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (actorUserId <= 0) return new(NotificationResultCode.Forbidden);
        try
        {
            if (await _repository.GetUserRoleAsync(actorUserId, cancellationToken) != Roles.Student)
                return new(NotificationResultCode.Forbidden);
            return await operation();
        }
        catch (NotificationStorageException) { return new(NotificationResultCode.Unavailable); }
    }
}
