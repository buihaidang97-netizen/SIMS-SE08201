using Microsoft.Extensions.Options;
using SIMS.Exceptions;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Patterns.Observer;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public sealed class AssignmentNotificationService : IAssignmentNotificationService
{
    private readonly IAssignmentNotificationRepository _repository;
    private readonly AssignmentPublisher _publisher;
    private readonly TimeProvider _timeProvider;
    private readonly AssignmentNotificationOptions _options;
    private readonly ILogger<AssignmentNotificationService> _logger;

    public AssignmentNotificationService(IAssignmentNotificationRepository repository, AssignmentPublisher publisher,
        TimeProvider timeProvider, IOptions<AssignmentNotificationOptions> options, ILogger<AssignmentNotificationService> logger)
    {
        _repository = repository;
        _publisher = publisher;
        _timeProvider = timeProvider;
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>Đọc bài tập đã lưu theo quyền giảng viên, chốt sự kiện/người nhận vào SQL rồi mới phát; gọi lại giữ cùng EventId.</summary>
    public async Task<AssignmentNotificationDispatchResult> PublishCreatedAsync(int actorUserId, int assignmentId, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (actorUserId <= 0) return new(AssignmentNotificationDispatchCode.Forbidden);
        if (assignmentId <= 0) return new(AssignmentNotificationDispatchCode.InvalidData);
        if (_repository.HasPendingUnitOfWork) return new(AssignmentNotificationDispatchCode.CommitRequired);

        AssignmentNotificationEventDto? snapshot = null;
        try
        {
            var prepared = await PrepareWithRetryAsync(actorUserId, assignmentId, cancellationToken);
            if (!prepared.Result.Succeeded) return prepared.Result;
            snapshot = prepared.Event!;
            if (snapshot.PublishedAt != null) return Result(AssignmentNotificationDispatchCode.Success, snapshot, alreadyPublished: true);
            if (snapshot.DueAt <= _timeProvider.GetUtcNow()) return Result(AssignmentNotificationDispatchCode.Expired, snapshot);

            var created = new AssignmentCreatedEvent(snapshot.EventId, snapshot.AssignmentId, snapshot.ClassRoomId,
                snapshot.Title, snapshot.CreatedAt, snapshot.DueAt, snapshot.StudentIds);
            try { await _publisher.PublishAsync(created, cancellationToken); }
            catch (AggregateException exception)
            {
                _logger.LogWarning(exception, "Phát sự kiện {EventId} chưa hoàn tất; giữ lại để thử lại.", snapshot.EventId);
                return Result(AssignmentNotificationDispatchCode.DeliveryFailed, snapshot);
            }

            await _repository.MarkPublishedAsync(snapshot.EventId, _timeProvider.GetUtcNow(), cancellationToken);
            return Result(AssignmentNotificationDispatchCode.Success, snapshot);
        }
        catch (Exception exception) when (exception is NotificationStorageException or NotificationEventConcurrencyException)
        {
            _logger.LogWarning(exception, "Chưa hoàn tất thông báo cho bài tập {AssignmentId}.", assignmentId);
            return Result(AssignmentNotificationDispatchCode.StorageUnavailable, snapshot);
        }
    }

    private async Task<(AssignmentNotificationDispatchResult Result, AssignmentNotificationEventDto? Event)> PrepareWithRetryAsync(
        int actor, int assignmentId, CancellationToken cancellationToken)
    {
        // Chỉ thử lại việc chuẩn bị khi đụng unique key/deadlock; không tạo lại bài tập hoặc retry mọi subscriber.
        for (var attempt = 0; ; attempt++)
        {
            try { return await PrepareAsync(actor, assignmentId, cancellationToken); }
            catch (NotificationEventConcurrencyException) when (attempt == 0) { cancellationToken.ThrowIfCancellationRequested(); }
        }
    }

    private async Task<(AssignmentNotificationDispatchResult Result, AssignmentNotificationEventDto? Event)> PrepareAsync(
        int actor, int assignmentId, CancellationToken cancellationToken)
    {
        // Phạm vi này phải dispose trước khi gọi Publisher/sink SQL.
        await using var transaction = await _repository.BeginPreparationAsync(cancellationToken);
        if (await _repository.GetUserRoleAsync(actor, cancellationToken) != Roles.Teacher)
            return (new(AssignmentNotificationDispatchCode.Forbidden), null);
        var source = await _repository.GetAssignmentAsync(assignmentId, cancellationToken);
        if (source == null) return (new(AssignmentNotificationDispatchCode.NotFound), null);
        if (source.TeacherId != actor) return (new(AssignmentNotificationDispatchCode.Forbidden), null);

        var existing = await _repository.GetEventAsync(assignmentId, cancellationToken);
        if (existing != null)
            return existing.ClassRoomId == source.ClassRoomId
                ? (Result(AssignmentNotificationDispatchCode.Success, existing), existing)
                : (Result(AssignmentNotificationDispatchCode.SourceChanged, existing), null);

        var title = source.Title.Trim();
        if (string.IsNullOrWhiteSpace(title) || title.Length > 500) return (new(AssignmentNotificationDispatchCode.InvalidData), null);
        DateTimeOffset dueAt;
        try
        {
            // datetime2 không giữ DateTime.Kind; diễn giải theo offset đã chốt, không dùng timezone của máy chạy.
            dueAt = new DateTimeOffset(DateTime.SpecifyKind(source.Deadline, DateTimeKind.Unspecified), _options.DeadlineUtcOffset).ToUniversalTime();
        }
        catch (ArgumentException) { return (new(AssignmentNotificationDispatchCode.InvalidData), null); }
        var createdAt = _timeProvider.GetUtcNow().ToUniversalTime();
        if (dueAt <= createdAt) return (new(AssignmentNotificationDispatchCode.Expired), null);

        var candidates = await _repository.GetRecipientCandidatesAsync(source.ClassRoomId, cancellationToken);
        var recipients = candidates.Where(item => item.StudentId > 0 && item.Role == Roles.Student && item.EnrollmentStatus == "Active")
            .Select(item => item.StudentId).Distinct().OrderBy(id => id).ToArray();
        var snapshot = new AssignmentNotificationEventDto(Guid.NewGuid(), source.AssignmentId, source.ClassRoomId, title,
            createdAt, dueAt, Array.AsReadOnly(recipients));
        await _repository.AddEventAsync(snapshot, cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return (Result(AssignmentNotificationDispatchCode.Success, snapshot), snapshot);
    }

    private static AssignmentNotificationDispatchResult Result(AssignmentNotificationDispatchCode code,
        AssignmentNotificationEventDto? snapshot, bool alreadyPublished = false)
        => new(code, snapshot?.EventId, snapshot?.StudentIds.Count ?? 0, alreadyPublished);
}
