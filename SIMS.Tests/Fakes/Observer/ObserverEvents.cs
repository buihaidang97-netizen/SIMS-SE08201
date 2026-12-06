using SIMS.Patterns.Observer;

namespace SIMS.Tests.Fakes.Observer;

internal static class ObserverEvents
{
    public static readonly DateTimeOffset CreatedAt = new(2026, 12, 4, 0, 0, 0, TimeSpan.Zero);

    public static AssignmentCreatedEvent Create(Guid? eventId = null, IEnumerable<int>? studentIds = null,
        TimeSpan? duration = null, string title = "Bài tập APDP")
        => new(eventId ?? Guid.NewGuid(), 100, 10, title, CreatedAt, CreatedAt + (duration ?? TimeSpan.FromDays(3)),
            studentIds ?? new[] { 21, 22, 23 });
}
