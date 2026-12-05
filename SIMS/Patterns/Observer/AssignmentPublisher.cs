namespace SIMS.Patterns.Observer;

public sealed class AssignmentPublisher
{
    private readonly object _gate = new();
    private readonly List<IAssignmentObserver> _observers = new();

    public AssignmentPublisher(IEnumerable<IAssignmentObserver> observers)
    {
        ArgumentNullException.ThrowIfNull(observers);
        foreach (var observer in observers) Subscribe(observer);
    }

    public bool Subscribe(IAssignmentObserver observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        lock (_gate)
        {
            if (_observers.Any(item => ReferenceEquals(item, observer))) return false;
            _observers.Add(observer);
            return true;
        }
    }

    public bool Unsubscribe(IAssignmentObserver observer)
    {
        ArgumentNullException.ThrowIfNull(observer);
        lock (_gate)
        {
            var index = _observers.FindIndex(item => ReferenceEquals(item, observer));
            if (index < 0) return false;
            _observers.RemoveAt(index);
            return true;
        }
    }

    /// <summary>Gọi mọi subscriber trong snapshot; gom lỗi sau cùng, hủy ngay khi caller yêu cầu.</summary>
    public async Task PublishAsync(AssignmentCreatedEvent assignment, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assignment);
        cancellationToken.ThrowIfCancellationRequested();
        IAssignmentObserver[] observers;
        lock (_gate) observers = _observers.ToArray();
        var failures = new List<Exception>();
        foreach (var observer in observers)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try { await observer.OnAssignmentCreatedAsync(assignment, cancellationToken); }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) { throw; }
            catch (Exception exception) { failures.Add(exception); }
        }
        if (failures.Count > 0) throw new AggregateException("One or more assignment observers failed.", failures);
    }
}
