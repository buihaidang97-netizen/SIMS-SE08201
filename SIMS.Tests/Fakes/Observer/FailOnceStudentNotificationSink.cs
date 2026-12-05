using SIMS.Patterns.Observer;

namespace SIMS.Tests.Fakes.Observer;

internal sealed class FailOnceStudentNotificationSink : IAssignmentNotificationSink
{
    private readonly IAssignmentNotificationSink _inner;
    private readonly int _studentId;
    private bool _failed;

    public FailOnceStudentNotificationSink(IAssignmentNotificationSink inner, int studentId)
    {
        _inner = inner;
        _studentId = studentId;
    }

    public Task DeliverAsync(AssignmentNotification notification, CancellationToken cancellationToken = default)
    {
        if (!_failed && notification.StudentId == _studentId)
        {
            _failed = true;
            throw new InvalidOperationException("Simulated delivery failure for one student.");
        }
        return _inner.DeliverAsync(notification, cancellationToken);
    }
}
