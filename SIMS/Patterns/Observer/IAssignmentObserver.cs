namespace SIMS.Patterns.Observer;

public interface IAssignmentObserver
{
    Task OnAssignmentCreatedAsync(AssignmentCreatedEvent assignment, CancellationToken cancellationToken = default);
}
