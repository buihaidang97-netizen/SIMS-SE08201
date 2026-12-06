namespace SIMS.Patterns.Observer;

// Chỉ lập lịch và dispatch khi được gọi; không tự khởi chạy timer/background service.
public sealed class DeadlineReminderScheduler : IAssignmentObserver, IDisposable
{
    private readonly IAssignmentNotificationSink _sink;
    private readonly TimeProvider _timeProvider;
    private readonly TimeSpan _leadTime;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly Dictionary<string, DeadlineReminder> _pending = new(StringComparer.Ordinal);
    private readonly Dictionary<string, DeadlineReminder> _completed = new(StringComparer.Ordinal);

    public DeadlineReminderScheduler(IAssignmentNotificationSink sink, TimeProvider? timeProvider = null, TimeSpan? leadTime = null)
    {
        ArgumentNullException.ThrowIfNull(sink);
        _sink = sink;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _leadTime = leadTime ?? TimeSpan.FromHours(24);
        if (_leadTime <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(leadTime));
    }

    /// <summary>Lập một nhắc hạn cho mỗi sinh viên; không đặt thời điểm nhắc trước lúc tạo bài.</summary>
    public async Task OnAssignmentCreatedAsync(AssignmentCreatedEvent assignment, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assignment);
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var notifyAt = assignment.DueAt - assignment.CreatedAt <= _leadTime
                ? assignment.CreatedAt : assignment.DueAt - _leadTime;
            foreach (var studentId in assignment.StudentIds)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var notification = new AssignmentNotification(assignment.EventId, assignment.AssignmentId, assignment.ClassRoomId,
                    studentId, AssignmentNotificationKind.DeadlineReminder, assignment.Title, assignment.DueAt);
                var reminder = new DeadlineReminder(notification, notifyAt);
                if (_completed.TryGetValue(notification.IdempotencyKey, out var completed))
                {
                    if (completed != reminder) throw new InvalidOperationException("Reminder key was reused with different content.");
                    continue;
                }
                if (_pending.TryGetValue(notification.IdempotencyKey, out var existing))
                {
                    if (existing != reminder) throw new InvalidOperationException("Reminder key was reused with different content.");
                }
                else _pending.Add(notification.IdempotencyKey, reminder);
            }
        }
        finally { _gate.Release(); }
    }

    /// <summary>Xử lý nhắc đã tới giờ nhưng chưa quá hạn; giữ lại các mục lỗi để thử lại.</summary>
    public async Task<int> DispatchDueAsync(CancellationToken cancellationToken = default)
    {
        await _gate.WaitAsync(cancellationToken);
        try
        {
            var processed = 0;
            var failures = new List<Exception>();
            foreach (var reminder in _pending.Values.OrderBy(item => item.NotifyAt).ThenBy(item => item.Notification.StudentId).ToArray())
            {
                cancellationToken.ThrowIfCancellationRequested();
                var now = _timeProvider.GetUtcNow();
                var notification = reminder.Notification;
                if (notification.DueAt <= now)
                {
                    _pending.Remove(notification.IdempotencyKey);
                    _completed.Add(notification.IdempotencyKey, reminder);
                    continue;
                }
                if (reminder.NotifyAt > now) continue;
                try
                {
                    await _sink.DeliverAsync(notification, cancellationToken);
                    _pending.Remove(notification.IdempotencyKey);
                    _completed.Add(notification.IdempotencyKey, reminder);
                    processed++;
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
                catch (Exception exception) { failures.Add(exception); }
            }
            if (failures.Count > 0) throw new AggregateException("Some deadline reminders failed.", failures);
            return processed;
        }
        finally { _gate.Release(); }
    }

    public void Dispose() => _gate.Dispose();
}
