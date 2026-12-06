namespace SIMS.Patterns.Observer;

public sealed class StudentNotifier : IAssignmentObserver
{
    private readonly IAssignmentNotificationSink _sink;

    public StudentNotifier(IAssignmentNotificationSink sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        _sink = sink;
    }

    /// <summary>Thông báo bài tập mới cho từng người nhận; một lỗi không chặn những người còn lại.</summary>
    public async Task OnAssignmentCreatedAsync(AssignmentCreatedEvent assignment, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assignment);
        cancellationToken.ThrowIfCancellationRequested();
        var failures = new List<Exception>();
        foreach (var studentId in assignment.StudentIds)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var notification = new AssignmentNotification(assignment.EventId, assignment.AssignmentId, assignment.ClassRoomId,
                studentId, AssignmentNotificationKind.AssignmentCreated, assignment.Title, assignment.DueAt);
            try { await _sink.DeliverAsync(notification, cancellationToken); }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception exception) { failures.Add(exception); }
        }
        if (failures.Count > 0) throw new AggregateException("Some assignment notifications failed.", failures);
    }
}
