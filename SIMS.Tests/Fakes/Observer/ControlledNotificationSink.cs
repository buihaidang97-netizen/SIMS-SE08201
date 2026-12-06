using System.Collections.Concurrent;
using SIMS.Patterns.Observer;

namespace SIMS.Tests.Fakes.Observer;

internal sealed class ControlledNotificationSink : IAssignmentNotificationSink
{
    private readonly InMemoryAssignmentNotificationSink _inner = new();

    public ConcurrentQueue<AssignmentNotification> Attempts { get; } = new();
    public Func<AssignmentNotification, CancellationToken, Task>? BeforeDelivery { get; set; }
    public Action<AssignmentNotification>? AfterDelivery { get; set; }
    public IReadOnlyList<AssignmentNotification> Notifications => _inner.GetNotifications();

    public async Task DeliverAsync(AssignmentNotification notification, CancellationToken cancellationToken = default)
    {
        Attempts.Enqueue(notification);
        if (BeforeDelivery != null) await BeforeDelivery(notification, cancellationToken);
        await _inner.DeliverAsync(notification, cancellationToken);
        AfterDelivery?.Invoke(notification);
    }
}
