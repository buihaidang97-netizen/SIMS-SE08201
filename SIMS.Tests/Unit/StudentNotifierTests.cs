using SIMS.Patterns.Observer;
using SIMS.Tests.Fakes.Observer;
using Xunit;

namespace SIMS.Tests.Unit;

public class StudentNotifierTests
{
    [Fact]
    public async Task Publish_BothSubscribers_NotifyNowAndRemindOnlyWhenDue()
    {
        var sink = new InMemoryAssignmentNotificationSink();
        var clock = new ObserverTimeProvider(ObserverEvents.CreatedAt);
        using var reminders = new DeadlineReminderScheduler(sink, clock);
        var publisher = new AssignmentPublisher(new IAssignmentObserver[] { new StudentNotifier(sink), reminders });

        await publisher.PublishAsync(ObserverEvents.Create());
        Assert.Equal(3, sink.GetNotifications().Count);
        Assert.All(sink.GetNotifications(), item => Assert.Equal(AssignmentNotificationKind.AssignmentCreated, item.Kind));
        Assert.Equal(0, await reminders.DispatchDueAsync());
        clock.Advance(TimeSpan.FromDays(2));
        Assert.Equal(3, await reminders.DispatchDueAsync());
        Assert.Equal(6, sink.GetNotifications().Count);
    }

    [Fact]
    public async Task RetrySameEvent_DoesNotDuplicateStudentNotifications()
    {
        var sink = new InMemoryAssignmentNotificationSink();
        var notifier = new StudentNotifier(sink);
        var assignment = ObserverEvents.Create(studentIds: new[] { 21, 21, 22, 23 });

        await notifier.OnAssignmentCreatedAsync(assignment);
        await notifier.OnAssignmentCreatedAsync(assignment);

        Assert.Equal(3, sink.GetNotifications().Count);
        Assert.All(sink.GetNotifications(), item =>
        {
            Assert.Equal(assignment.EventId, item.EventId);
            Assert.Equal(assignment.AssignmentId, item.AssignmentId);
            Assert.Equal(assignment.ClassRoomId, item.ClassRoomId);
            Assert.Equal(assignment.DueAt, item.DueAt);
        });
    }

    [Fact]
    public async Task FailedStudent_DoesNotBlockOthers_RetryFillsMissingDelivery()
    {
        var sink = new ControlledNotificationSink
        {
            BeforeDelivery = (notification, _) => notification.StudentId == 22 ? throw new IOException("temporary") : Task.CompletedTask
        };
        var notifier = new StudentNotifier(sink);
        var assignment = ObserverEvents.Create();

        await Assert.ThrowsAsync<AggregateException>(() => notifier.OnAssignmentCreatedAsync(assignment));
        Assert.Equal(new[] { 21, 23 }, sink.Notifications.Select(item => item.StudentId).OrderBy(id => id));
        sink.BeforeDelivery = null;
        await notifier.OnAssignmentCreatedAsync(assignment);
        Assert.Equal(3, sink.Notifications.Count);
    }

    [Fact]
    public async Task FailureInNotifier_DoesNotStopReminderSubscriber()
    {
        var sink = new ControlledNotificationSink
        {
            BeforeDelivery = (notification, _) => notification.Kind == AssignmentNotificationKind.AssignmentCreated
                ? throw new IOException("temporary") : Task.CompletedTask
        };
        var clock = new ObserverTimeProvider(ObserverEvents.CreatedAt.AddDays(2));
        using var reminders = new DeadlineReminderScheduler(sink, clock);
        var publisher = new AssignmentPublisher(new IAssignmentObserver[] { new StudentNotifier(sink), reminders });

        await Assert.ThrowsAsync<AggregateException>(() => publisher.PublishAsync(ObserverEvents.Create()));
        Assert.Equal(3, await reminders.DispatchDueAsync());
        Assert.All(sink.Notifications, item => Assert.Equal(AssignmentNotificationKind.DeadlineReminder, item.Kind));
    }

    [Fact]
    public async Task ConcurrentDelivery_UsesAtomicIdempotencyKeys()
    {
        var sink = new InMemoryAssignmentNotificationSink();
        var notifier = new StudentNotifier(sink);
        var assignment = ObserverEvents.Create();

        await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Task.Run(() => notifier.OnAssignmentCreatedAsync(assignment))));

        Assert.Equal(3, sink.GetNotifications().Count);
    }

    [Fact]
    public async Task ReusingKeyWithDifferentContent_DoesNotOverwriteOriginal()
    {
        var sink = new InMemoryAssignmentNotificationSink();
        var notifier = new StudentNotifier(sink);
        var assignment = ObserverEvents.Create();
        await notifier.OnAssignmentCreatedAsync(assignment);

        await Assert.ThrowsAsync<AggregateException>(() => notifier.OnAssignmentCreatedAsync(ObserverEvents.Create(eventId: assignment.EventId, title: "Different")));
        Assert.All(sink.GetNotifications(), item => Assert.Equal(assignment.Title, item.Title));
    }

    [Fact]
    public async Task CallerCancellation_StopsRemainingStudents_AndRetryDoesNotDuplicate()
    {
        using var cancellation = new CancellationTokenSource();
        var sink = new ControlledNotificationSink { AfterDelivery = _ => cancellation.Cancel() };
        var notifier = new StudentNotifier(sink);
        var assignment = ObserverEvents.Create();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => notifier.OnAssignmentCreatedAsync(assignment, cancellation.Token));
        Assert.Single(sink.Notifications);
        sink.AfterDelivery = null;
        await notifier.OnAssignmentCreatedAsync(assignment);
        Assert.Equal(3, sink.Notifications.Count);
    }

    [Fact]
    public async Task NoRecipients_ProducesNoNotifications()
    {
        var sink = new InMemoryAssignmentNotificationSink();

        await new StudentNotifier(sink).OnAssignmentCreatedAsync(ObserverEvents.Create(studentIds: Array.Empty<int>()));

        Assert.Empty(sink.GetNotifications());
    }
}
