using System.Collections.Concurrent;
using SIMS.Patterns.Observer;

namespace SIMS.Tests.Fakes.Observer;

internal sealed class RecordingAssignmentObserver : IAssignmentObserver
{
    public ConcurrentQueue<AssignmentCreatedEvent> Events { get; } = new();
    public Func<AssignmentCreatedEvent, CancellationToken, Task>? OnReceived { get; set; }

    public Task OnAssignmentCreatedAsync(AssignmentCreatedEvent assignment, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Events.Enqueue(assignment);
        return OnReceived?.Invoke(assignment, cancellationToken) ?? Task.CompletedTask;
    }
}
