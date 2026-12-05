using SIMS.Patterns.Observer;
using SIMS.Tests.Fakes.Observer;
using Xunit;

namespace SIMS.Tests.Unit;

public class AssignmentPublisherTests
{
    [Fact]
    public async Task Publish_CallsEveryDistinctSubscriberOnce()
    {
        var observers = Enumerable.Range(0, 10).Select(_ => new RecordingAssignmentObserver()).ToArray();
        var publisher = new AssignmentPublisher(observers);
        Assert.False(publisher.Subscribe(observers[0]));
        var assignment = ObserverEvents.Create();

        await publisher.PublishAsync(assignment);

        Assert.All(observers, observer => Assert.Same(assignment, Assert.Single(observer.Events)));
    }

    [Fact]
    public async Task Unsubscribe_StopsFutureDelivery()
    {
        var observer = new RecordingAssignmentObserver();
        var publisher = new AssignmentPublisher(new[] { observer });
        Assert.True(publisher.Unsubscribe(observer));
        Assert.False(publisher.Unsubscribe(observer));

        await publisher.PublishAsync(ObserverEvents.Create());

        Assert.Empty(observer.Events);
    }

    [Fact]
    public async Task SubscriptionChanges_DuringPublish_ApplyToNextSnapshot()
    {
        var first = new RecordingAssignmentObserver();
        var removed = new RecordingAssignmentObserver();
        var added = new RecordingAssignmentObserver();
        var publisher = new AssignmentPublisher(new[] { first, removed });
        first.OnReceived = (_, _) =>
        {
            publisher.Unsubscribe(removed);
            publisher.Subscribe(added);
            return Task.CompletedTask;
        };

        await publisher.PublishAsync(ObserverEvents.Create());
        Assert.Single(removed.Events);
        Assert.Empty(added.Events);
        await publisher.PublishAsync(ObserverEvents.Create());
        Assert.Single(removed.Events);
        Assert.Single(added.Events);
    }

    [Fact]
    public async Task FailingSubscribers_DoNotBlockOthers_AndFailuresAreReported()
    {
        var first = new RecordingAssignmentObserver { OnReceived = (_, _) => throw new InvalidOperationException("first") };
        var second = new RecordingAssignmentObserver();
        var third = new RecordingAssignmentObserver { OnReceived = (_, _) => throw new IOException("third") };
        var publisher = new AssignmentPublisher(new[] { first, second, third });

        var failure = await Assert.ThrowsAsync<AggregateException>(() => publisher.PublishAsync(ObserverEvents.Create()));

        Assert.Equal(2, failure.InnerExceptions.Count);
        Assert.Single(second.Events);
        Assert.Single(third.Events);
    }

    [Fact]
    public async Task CallerCancellation_StopsRemainingSubscribers()
    {
        using var cancellation = new CancellationTokenSource();
        var first = new RecordingAssignmentObserver { OnReceived = (_, _) => { cancellation.Cancel(); return Task.CompletedTask; } };
        var second = new RecordingAssignmentObserver();
        var publisher = new AssignmentPublisher(new[] { first, second });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => publisher.PublishAsync(ObserverEvents.Create(), cancellation.Token));

        Assert.Single(first.Events);
        Assert.Empty(second.Events);
    }

    [Fact]
    public async Task UnrelatedCancellation_IsFailureAndDoesNotStopOtherSubscribers()
    {
        var first = new RecordingAssignmentObserver { OnReceived = (_, _) => throw new OperationCanceledException() };
        var second = new RecordingAssignmentObserver();
        var publisher = new AssignmentPublisher(new[] { first, second });

        await Assert.ThrowsAsync<AggregateException>(() => publisher.PublishAsync(ObserverEvents.Create()));

        Assert.Single(second.Events);
    }

    [Fact]
    public async Task AlreadyCancelled_DoesNotInvokeSubscribers()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var observer = new RecordingAssignmentObserver();
        var publisher = new AssignmentPublisher(new[] { observer });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => publisher.PublishAsync(ObserverEvents.Create(), cancellation.Token));
        Assert.Empty(observer.Events);
    }

    [Fact]
    public async Task EmptySubscriberList_IsAllowed()
    {
        await new AssignmentPublisher(Array.Empty<IAssignmentObserver>()).PublishAsync(ObserverEvents.Create());
    }

    [Fact]
    public async Task ConcurrentPublish_DeliversEachEventToEachObserver()
    {
        var first = new RecordingAssignmentObserver();
        var second = new RecordingAssignmentObserver();
        var publisher = new AssignmentPublisher(new[] { first, second });
        var events = Enumerable.Range(0, 20).Select(_ => ObserverEvents.Create()).ToArray();

        await Task.WhenAll(events.Select(assignment => Task.Run(() => publisher.PublishAsync(assignment))));

        Assert.Equal(20, first.Events.Count);
        Assert.Equal(20, second.Events.Select(assignment => assignment.EventId).Distinct().Count());
    }
}
