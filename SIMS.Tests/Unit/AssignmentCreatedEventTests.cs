using SIMS.Patterns.Observer;
using SIMS.Tests.Fakes.Observer;
using Xunit;

namespace SIMS.Tests.Unit;

public class AssignmentCreatedEventTests
{
    [Fact]
    public void Event_CopiesAndDeduplicatesRecipients_BeforeInputCanChange()
    {
        var source = new List<int> { 21, 22, 21, 23 };
        var assignment = ObserverEvents.Create(studentIds: source, title: "  Bài tập mới  ");
        source.Clear();

        Assert.Equal(new[] { 21, 22, 23 }, assignment.StudentIds);
        Assert.Equal("Bài tập mới", assignment.Title);
        Assert.Throws<NotSupportedException>(() => ((IList<int>)assignment.StudentIds).Add(99));
    }

    [Fact]
    public void Event_RejectsInvalidIdentityOrDeadline()
    {
        Assert.Throws<ArgumentException>(() => ObserverEvents.Create(eventId: Guid.Empty));
        Assert.Throws<ArgumentOutOfRangeException>(() => new AssignmentCreatedEvent(Guid.NewGuid(), 0, 10, "Title", ObserverEvents.CreatedAt,
            ObserverEvents.CreatedAt.AddDays(1), new[] { 21 }));
        Assert.Throws<ArgumentException>(() => ObserverEvents.Create(duration: TimeSpan.Zero));
        Assert.Throws<ArgumentException>(() => ObserverEvents.Create(duration: TimeSpan.FromHours(-1)));
        Assert.Throws<ArgumentException>(() => ObserverEvents.Create(studentIds: new[] { 21, 0 }));
        Assert.Throws<ArgumentException>(() => ObserverEvents.Create(title: " "));
    }

    [Fact]
    public void Event_AllowsEmptyClassAndExplicitTimezoneOffsets()
    {
        var created = ObserverEvents.CreatedAt.ToOffset(TimeSpan.FromHours(7));
        var assignment = new AssignmentCreatedEvent(Guid.NewGuid(), 100, 10, "Title", created,
            created.AddDays(1).ToUniversalTime(), Array.Empty<int>());

        Assert.Empty(assignment.StudentIds);
        Assert.Equal(TimeSpan.FromDays(1), assignment.DueAt - assignment.CreatedAt);
    }
}
