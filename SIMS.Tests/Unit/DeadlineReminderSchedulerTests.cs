using SIMS.Patterns.Observer;
using SIMS.Tests.Fakes.Observer;
using Xunit;

namespace SIMS.Tests.Unit;

public class DeadlineReminderSchedulerTests
{
    [Fact]
    public async Task DefaultLeadTime_WaitsUntil24HoursBeforeDeadline_AndOnlyProcessesOnce()
    {
        var sink = new InMemoryAssignmentNotificationSink();
        var clock = new ObserverTimeProvider(ObserverEvents.CreatedAt);
        using var scheduler = new DeadlineReminderScheduler(sink, clock);
        var assignment = ObserverEvents.Create();
        await scheduler.OnAssignmentCreatedAsync(assignment);
        await scheduler.OnAssignmentCreatedAsync(assignment);

        Assert.Equal(0, await scheduler.DispatchDueAsync());
        clock.Advance(TimeSpan.FromDays(2));
        Assert.Equal(3, await scheduler.DispatchDueAsync());
        await scheduler.OnAssignmentCreatedAsync(assignment);
        Assert.Equal(0, await scheduler.DispatchDueAsync());
        Assert.Equal(3, sink.GetNotifications().Count);
    }

    [Fact]
    public async Task ShortDeadline_ClampsReminderToCreationTime()
    {
        var sink = new InMemoryAssignmentNotificationSink();
        var clock = new ObserverTimeProvider(ObserverEvents.CreatedAt.AddHours(-1));
        using var scheduler = new DeadlineReminderScheduler(sink, clock);
        await scheduler.OnAssignmentCreatedAsync(ObserverEvents.Create(duration: TimeSpan.FromHours(1)));

        Assert.Equal(0, await scheduler.DispatchDueAsync());
        clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(3, await scheduler.DispatchDueAsync());
    }

    [Fact]
    public async Task ExactDeadlineOrPastDeadline_DoesNotDispatchReminders()
    {
        var sink = new InMemoryAssignmentNotificationSink();
        var clock = new ObserverTimeProvider(ObserverEvents.CreatedAt.AddDays(3));
        using var scheduler = new DeadlineReminderScheduler(sink, clock);
        var assignment = ObserverEvents.Create();
        await scheduler.OnAssignmentCreatedAsync(assignment);

        Assert.Equal(0, await scheduler.DispatchDueAsync());
        clock.Advance(TimeSpan.FromDays(1));
        await scheduler.OnAssignmentCreatedAsync(assignment);
        Assert.Equal(0, await scheduler.DispatchDueAsync());
        Assert.Empty(sink.GetNotifications());
    }

    [Fact]
    public async Task ExplicitOffset_UsesActualInstantForReminderBoundary()
    {
        var sink = new InMemoryAssignmentNotificationSink();
        var clock = new ObserverTimeProvider(ObserverEvents.CreatedAt.AddDays(2));
        using var scheduler = new DeadlineReminderScheduler(sink, clock);
        var assignment = new AssignmentCreatedEvent(Guid.NewGuid(), 100, 10, "Title", ObserverEvents.CreatedAt,
            ObserverEvents.CreatedAt.AddDays(3).ToOffset(TimeSpan.FromHours(7)), new[] { 21 });

        await scheduler.OnAssignmentCreatedAsync(assignment);

        Assert.Equal(1, await scheduler.DispatchDueAsync());
    }

    [Fact]
    public async Task FailedReminder_RemainsPending_WhileSuccessfulStudentsAreNotRetried()
    {
        var sink = new ControlledNotificationSink
        {
            BeforeDelivery = (notification, _) => notification.StudentId == 22 ? throw new IOException("temporary") : Task.CompletedTask
        };
        var clock = new ObserverTimeProvider(ObserverEvents.CreatedAt.AddDays(2));
        using var scheduler = new DeadlineReminderScheduler(sink, clock);
        await scheduler.OnAssignmentCreatedAsync(ObserverEvents.Create());

        await Assert.ThrowsAsync<AggregateException>(() => scheduler.DispatchDueAsync());
        sink.BeforeDelivery = null;
        Assert.Equal(1, await scheduler.DispatchDueAsync());
        Assert.Equal(3, sink.Notifications.Count);
        Assert.Single(sink.Attempts, item => item.StudentId == 21);
        Assert.Equal(2, sink.Attempts.Count(item => item.StudentId == 22));
    }

    [Fact]
    public async Task ConcurrentDispatch_WaitsForActiveBatch_WithoutDuplicatingDelivery()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var sink = new ControlledNotificationSink
        {
            BeforeDelivery = async (_, token) => { entered.TrySetResult(); await release.Task.WaitAsync(token); }
        };
        var clock = new ObserverTimeProvider(ObserverEvents.CreatedAt.AddDays(2));
        using var scheduler = new DeadlineReminderScheduler(sink, clock);
        await scheduler.OnAssignmentCreatedAsync(ObserverEvents.Create());

        var first = scheduler.DispatchDueAsync();
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var second = scheduler.DispatchDueAsync();
        Assert.False(second.IsCompleted);
        release.SetResult();
        var counts = await Task.WhenAll(first, second).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(3, counts.Sum());
        Assert.Equal(3, sink.Notifications.Count);
    }

    [Fact]
    public async Task Cancellation_ReleasesLockAndKeepsRemainingRemindersForRetry()
    {
        using var cancellation = new CancellationTokenSource();
        var sink = new ControlledNotificationSink { AfterDelivery = _ => cancellation.Cancel() };
        var clock = new ObserverTimeProvider(ObserverEvents.CreatedAt.AddDays(2));
        using var scheduler = new DeadlineReminderScheduler(sink, clock);
        await scheduler.OnAssignmentCreatedAsync(ObserverEvents.Create());

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => scheduler.DispatchDueAsync(cancellation.Token));
        sink.AfterDelivery = null;
        Assert.Equal(2, await scheduler.DispatchDueAsync());
        Assert.Equal(3, sink.Notifications.Count);
    }

    [Fact]
    public async Task ClockCrossesDeadline_DoesNotCallSinkForRemainingExpiredJobs()
    {
        var clock = new ObserverTimeProvider(ObserverEvents.CreatedAt.AddDays(2));
        var sink = new ControlledNotificationSink { AfterDelivery = _ => clock.Advance(TimeSpan.FromDays(1)) };
        using var scheduler = new DeadlineReminderScheduler(sink, clock);
        await scheduler.OnAssignmentCreatedAsync(ObserverEvents.Create());

        Assert.Equal(1, await scheduler.DispatchDueAsync());
        Assert.Single(sink.Notifications);
    }

    [Fact]
    public async Task ChangedContentWithSameKey_IsRejectedBeforeAndAfterCompletion()
    {
        var sink = new InMemoryAssignmentNotificationSink();
        var clock = new ObserverTimeProvider(ObserverEvents.CreatedAt.AddDays(2));
        using var scheduler = new DeadlineReminderScheduler(sink, clock);
        var assignment = ObserverEvents.Create();
        var changed = ObserverEvents.Create(eventId: assignment.EventId, title: "Different");
        await scheduler.OnAssignmentCreatedAsync(assignment);

        await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.OnAssignmentCreatedAsync(changed));
        await scheduler.DispatchDueAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => scheduler.OnAssignmentCreatedAsync(changed));
        Assert.Equal(3, sink.GetNotifications().Count);
    }

    [Fact]
    public void LeadTime_MustBePositive()
    {
        var sink = new InMemoryAssignmentNotificationSink();
        Assert.Throws<ArgumentOutOfRangeException>(() => new DeadlineReminderScheduler(sink, leadTime: TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new DeadlineReminderScheduler(sink, leadTime: TimeSpan.FromMinutes(-1)));
    }
}
