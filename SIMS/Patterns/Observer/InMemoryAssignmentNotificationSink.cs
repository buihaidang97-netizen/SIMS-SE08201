namespace SIMS.Patterns.Observer;

// Chỉ ghi nhận trong bộ nhớ để demo/test, không gửi email, push hoặc tin nhắn bên ngoài.
public sealed class InMemoryAssignmentNotificationSink : IAssignmentNotificationSink
{
    private readonly object _gate = new();
    private readonly Dictionary<string, AssignmentNotification> _notifications = new(StringComparer.Ordinal);

    public Task DeliverAsync(AssignmentNotification notification, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notification);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_gate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (_notifications.TryGetValue(notification.IdempotencyKey, out var existing))
            {
                if (existing != notification) throw new InvalidOperationException("Notification key was reused with different content.");
            }
            else _notifications.Add(notification.IdempotencyKey, notification);
        }
        return Task.CompletedTask;
    }

    public IReadOnlyList<AssignmentNotification> GetNotifications()
    {
        lock (_gate) return Array.AsReadOnly(_notifications.Values.ToArray());
    }
}
