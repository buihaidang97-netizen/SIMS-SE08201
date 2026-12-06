namespace SIMS.Patterns.Observer;

public sealed class AssignmentCreatedEvent
{
    public AssignmentCreatedEvent(Guid eventId, int assignmentId, int classRoomId, string title,
        DateTimeOffset createdAt, DateTimeOffset dueAt, IEnumerable<int> studentIds)
    {
        if (eventId == Guid.Empty) throw new ArgumentException("EventId must not be empty.", nameof(eventId));
        if (assignmentId <= 0) throw new ArgumentOutOfRangeException(nameof(assignmentId));
        if (classRoomId <= 0) throw new ArgumentOutOfRangeException(nameof(classRoomId));
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentNullException.ThrowIfNull(studentIds);
        if (dueAt <= createdAt) throw new ArgumentException("Deadline must be after creation time.", nameof(dueAt));
        var recipients = studentIds.Distinct().ToArray();
        if (recipients.Any(studentId => studentId <= 0)) throw new ArgumentException("StudentIds must be positive.", nameof(studentIds));

        EventId = eventId;
        AssignmentId = assignmentId;
        ClassRoomId = classRoomId;
        Title = title.Trim();
        CreatedAt = createdAt;
        DueAt = dueAt;
        StudentIds = Array.AsReadOnly(recipients);
    }

    public Guid EventId { get; }
    public int AssignmentId { get; }
    public int ClassRoomId { get; }
    public string Title { get; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset DueAt { get; }
    public IReadOnlyList<int> StudentIds { get; }
}
