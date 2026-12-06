using Microsoft.Extensions.Options;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Patterns.Observer;
using SIMS.Services;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes.Observer;

namespace SIMS.Tests.Unit;

public sealed class DeadlineReminderServiceTests
{
    private static readonly DateTimeOffset Created = new(2026, 12, 6, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Due = Created.AddHours(48);

    [Theory]
    [InlineData(25, 0, 0)]
    [InlineData(24, 1, 0)]
    [InlineData(3, 1, 0)]
    [InlineData(2, 0, 1)]
    [InlineData(1, 0, 1)]
    [InlineData(0, 0, 0)]
    [InlineData(-1, 0, 0)]
    public async Task DeliveryWindows_SendOnlyTheCurrentMilestone(int hoursLeft, int dayJobs, int hourJobs)
    {
        var repository = Repository();
        var result = await Service(repository, Due.AddHours(-hoursLeft)).RunOnceAsync();
        Assert.Equal(dayJobs + hourJobs, result.SentJobs);
        Assert.Equal(dayJobs, repository.Notifications.Count(item => item.Kind == AssignmentNotificationKind.DeadlineReminder24Hours));
        Assert.Equal(hourJobs, repository.Notifications.Count(item => item.Kind == AssignmentNotificationKind.DeadlineReminder2Hours));
        Assert.Equal(1, repository.Commits);
        Assert.Equal(1, repository.Disposals);
    }

    [Theory]
    [InlineData(12, 1)]
    [InlineData(2, 1)]
    [InlineData(1, 0)]
    public async Task CreatedAfterMilestone_SkipsElapsedLeadTime(int hoursUntilDue, int expectedNotifications)
    {
        var repository = Repository();
        var due = Created.AddHours(hoursUntilDue);
        repository.Sources[0] = repository.Sources[0] with { Deadline = due.ToOffset(TimeSpan.FromHours(7)).DateTime };
        await Service(repository, Created).RunOnceAsync();
        await Service(repository, due.AddHours(-1)).RunOnceAsync();
        Assert.Equal(expectedNotifications, repository.Notifications.Count);
        Assert.DoesNotContain(repository.Notifications, item => item.Kind == AssignmentNotificationKind.DeadlineReminder24Hours);
    }

    [Fact]
    public async Task Recipients_AreCurrentExactActiveStudents_WithDistinctPositiveIds()
    {
        var repository = Repository();
        await Service(repository, Created).RunOnceAsync();
        repository.Candidates =
        [
            new(1, Roles.Student, "Withdrawn"), new(2, Roles.Teacher, "Active"),
            new(3, "STUDENT ", "Active"), new(4, Roles.Student, "Active "),
            new(5, "student", "Active"), new(6, Roles.Student, "active"),
            new(7, Roles.Student, "Active"), new(7, Roles.Student, "Active"), new(0, Roles.Student, "Active")
        ];
        var result = await Service(repository, Due.AddHours(-24)).RunOnceAsync();
        Assert.Equal(1, result.Notifications);
        var notification = Assert.Single(repository.Notifications);
        Assert.Equal(7, notification.StudentId);
        Assert.Equal("Bài tập", notification.Title);
        Assert.Equal(Due, notification.DueAt);
    }

    [Fact]
    public async Task DeadlineChangedAndRestored_CancelsOldPendingJobs_AndNeverResendsSentJob()
    {
        var repository = Repository();
        await Service(repository, Due.AddHours(-24)).RunOnceAsync();
        var newDue = Due.AddDays(3);
        var original = repository.Sources[0];
        repository.Sources[0] = original with { Deadline = newDue.ToOffset(TimeSpan.FromHours(7)).DateTime };
        var moved = await Service(repository, Due.AddHours(-23)).RunOnceAsync();
        Assert.Equal(1, moved.CancelledJobs);
        Assert.Equal(2, moved.ScheduledJobs);
        repository.Sources[0] = original;
        var restored = await Service(repository, Due.AddHours(-2)).RunOnceAsync();
        Assert.Equal(2, restored.CancelledJobs);
        Assert.Equal(1, restored.Notifications);
        Assert.Equal(2, repository.Notifications.Count);
        Assert.Equal(2, repository.Notifications.Select(item => item.Kind).Distinct().Count());
    }

    [Theory]
    [InlineData("missing")]
    [InlineData("class")]
    [InlineData("title")]
    [InlineData("long-title")]
    [InlineData("expired")]
    public async Task InvalidOrMissingSource_CancelsPendingJobsWithoutDelivery(string change)
    {
        var repository = Repository();
        await Service(repository, Created).RunOnceAsync();
        var source = repository.Sources[0];
        if (change == "missing") repository.Sources.Clear();
        else repository.Sources[0] = change switch
        {
            "class" => source with { ClassRoomId = 99 },
            "title" => source with { Title = " " },
            "long-title" => source with { Title = new string('a', 501) },
            _ => source with { Deadline = Created.ToOffset(TimeSpan.FromHours(7)).DateTime }
        };
        var result = await Service(repository, Due.AddHours(-24)).RunOnceAsync();
        Assert.Equal(2, result.CancelledJobs);
        Assert.Empty(repository.Notifications);
    }

    [Fact]
    public async Task EmptyRoster_CompletesCurrentMilestone_AndBatchLimitLeavesOtherJobsPending()
    {
        var repository = Repository();
        repository.Sources.Add(repository.Sources[0] with { EventId = Guid.NewGuid(), AssignmentId = 2 });
        repository.Candidates = [];
        var first = await Service(repository, Due.AddHours(-24), 1).RunOnceAsync();
        Assert.Equal(1, first.SentJobs);
        Assert.Equal(0, first.Notifications);
        repository.Candidates = [new(1, Roles.Student, "Active")];
        var second = await Service(repository, Due.AddHours(-24), 1).RunOnceAsync();
        Assert.Equal(1, second.Notifications);
        Assert.Equal(0, (await Service(repository, Due.AddHours(-24), 1).RunOnceAsync()).SentJobs);
    }

    [Fact]
    public async Task BusyLock_DoesNotReadOrWrite_AndFailureDisposesWithoutCommit()
    {
        var repository = Repository();
        repository.LockBusy = true;
        Assert.True((await Service(repository, Created).RunOnceAsync()).LockBusy);
        Assert.Equal(0, repository.Reads);
        Assert.Equal(0, repository.Commits);
        repository.LockBusy = false;
        repository.FailRead = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => Service(repository, Created).RunOnceAsync());
        Assert.Equal(1, repository.Disposals);
        Assert.Equal(0, repository.Commits);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(501)]
    public async Task InvalidBatch_IsRejectedBeforeStartingTransaction(int batch)
    {
        var repository = Repository();
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => Service(repository, Created, batch).RunOnceAsync());
        Assert.Equal(0, repository.Starts);
    }

    private static DeadlineReminderService Service(MemoryRepository repository, DateTimeOffset now, int batch = 100)
        => new(repository, new ObserverTimeProvider(now),
            Options.Create(new AssignmentNotificationOptions { DeadlineUtcOffset = TimeSpan.FromHours(7) }),
            Options.Create(new DeadlineReminderOptions { MaxDeliveriesPerCycle = batch }));

    private static MemoryRepository Repository() => new()
    {
        Sources = [new(Guid.NewGuid(), Created, 1, 1, 1, "  Bài tập  ", Due.ToOffset(TimeSpan.FromHours(7)).DateTime)],
        Candidates = [new(1, Roles.Student, "Active")]
    };

    private sealed class MemoryRepository : IDeadlineReminderRepository
    {
        public List<DeadlineReminderSourceDto> Sources = [];
        public List<AssignmentDeadlineReminder> Jobs = [];
        public IReadOnlyList<NotificationRecipientCandidateDto> Candidates = [];
        public List<AssignmentNotification> Notifications = [];
        public bool LockBusy, FailRead;
        public int Starts, Reads, Commits, Disposals;
        public Task<IDeadlineReminderTransaction?> TryBeginCycleAsync(CancellationToken cancellationToken = default)
        {
            Starts++;
            return Task.FromResult<IDeadlineReminderTransaction?>(LockBusy ? null : new Transaction(this));
        }
        public Task<IReadOnlyList<DeadlineReminderSourceDto>> GetSourcesAsync(CancellationToken cancellationToken = default)
        {
            Reads++;
            if (FailRead) throw new InvalidOperationException("Storage read failed");
            return Task.FromResult<IReadOnlyList<DeadlineReminderSourceDto>>(Sources);
        }
        public Task<IReadOnlyList<AssignmentDeadlineReminder>> GetJobsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<AssignmentDeadlineReminder>>(Jobs);
        public Task<IReadOnlyList<NotificationRecipientCandidateDto>> GetRecipientCandidatesAsync(int classRoomId,
            CancellationToken cancellationToken = default) => Task.FromResult(Candidates);
        public void AddJob(AssignmentDeadlineReminder job) => Jobs.Add(job);
        public void AddNotification(AssignmentNotification notification, DateTimeOffset createdAt) => Notifications.Add(notification);
        private sealed class Transaction(MemoryRepository repository) : IDeadlineReminderTransaction
        {
            public Task CommitAsync(CancellationToken cancellationToken = default) { repository.Commits++; return Task.CompletedTask; }
            public ValueTask DisposeAsync() { repository.Disposals++; return ValueTask.CompletedTask; }
        }
    }
}
