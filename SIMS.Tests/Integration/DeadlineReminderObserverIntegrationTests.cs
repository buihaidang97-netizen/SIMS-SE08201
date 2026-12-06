using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Patterns.Observer;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.SimsDB;
using SIMS.Tests.Fakes;
using SIMS.Tests.Fakes.Observer;

namespace SIMS.Tests.Integration;

[Trait("Category", "SqlServer")]
public sealed class DeadlineReminderObserverIntegrationTests : IAsyncLifetime
{
    private readonly AttendanceSqlServerFixture _fixture = new();
    private static readonly DateTimeOffset Now = new(2026, 12, 6, 0, 0, 0, TimeSpan.Zero);
    private readonly ObserverTimeProvider _clock = new(Now);
    public Task InitializeAsync() => _fixture.InitializeAsync();
    public Task DisposeAsync() => _fixture.DisposeAsync();

    private ServiceProvider Provider(bool failNotifier = false)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddScoped(_ => _fixture.CreateContext());
        services.AddSingleton<TimeProvider>(_clock);
        services.Configure<AssignmentNotificationOptions>(options => options.DeadlineUtcOffset = TimeSpan.FromHours(7));
        services.Configure<DeadlineReminderOptions>(options => options.MaxDeliveriesPerCycle = 100);
        services.AddScoped<IDeadlineReminderRepository, DeadlineReminderRepository>();
        services.AddScoped<IDeadlineReminderService, DeadlineReminderService>();
        services.AddScoped<IAssignmentNotificationRepository, AssignmentNotificationRepository>();
        services.AddScoped<IAssignmentNotificationService, AssignmentNotificationService>();
        services.AddScoped<IStudentNotificationRepository, StudentNotificationRepository>();
        services.AddScoped<IAssignmentNotificationSink, SqlAssignmentNotificationSink>();
        if (failNotifier) services.AddScoped<IAssignmentObserver>(_ => new RecordingAssignmentObserver
        {
            OnReceived = (_, _) => throw new InvalidOperationException("Student delivery unavailable")
        });
        else services.AddScoped<IAssignmentObserver, StudentNotifier>();
        services.AddScoped<IAssignmentObserver, DeadlineReminderObserver>();
        services.AddScoped<AssignmentPublisher>();
        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    private async Task<NotificationScenario> SeedAsync()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using var db = _fixture.CreateContext();
        (await db.Assignments.FindAsync(data.AssignmentId))!.Deadline = Now.AddHours(48).ToOffset(TimeSpan.FromHours(7)).DateTime;
        await db.SaveChangesAsync();
        return data;
    }

    [Fact]
    public async Task PublishCreated_CallsBothSubscribers_AndWorkerResumesPersistedMilestonesWithoutDuplicates()
    {
        var data = await SeedAsync();
        await using var provider = Provider();
        await using (var scope = provider.CreateAsyncScope())
        {
            var observers = scope.ServiceProvider.GetServices<IAssignmentObserver>().ToArray();
            Assert.IsType<StudentNotifier>(observers[0]);
            Assert.IsType<DeadlineReminderObserver>(observers[1]);
            var service = scope.ServiceProvider.GetRequiredService<IAssignmentNotificationService>();
            Assert.True((await service.PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId)).Succeeded);
            // Subscriber đã commit lịch SQL mà không cần worker chạy trước.
            await using var read = _fixture.CreateContext();
            Assert.Equal(3, await read.StudentNotifications.CountAsync(item => item.Kind == AssignmentNotificationKind.AssignmentCreated));
            Assert.Equal(2, await read.AssignmentDeadlineReminders.CountAsync(item => item.Status == "Pending"));
            // Subscriber dùng scope khác; không để entity lịch trong context của publisher.
            Assert.DoesNotContain(scope.ServiceProvider.GetRequiredService<SimsDbContext>().ChangeTracker.Entries(),
                entry => entry.Entity is SIMS.SimsDB.Entities.AssignmentDeadlineReminder);
            Assert.True((await service.PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId)).AlreadyPublished);
        }
        _clock.Advance(TimeSpan.FromHours(24));
        await using (var scope = provider.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<IDeadlineReminderService>().RunOnceAsync();
            Assert.Equal(3, result.Notifications);
        }
        _clock.Advance(TimeSpan.FromHours(22));
        await using (var scope = provider.CreateAsyncScope())
        {
            var service = scope.ServiceProvider.GetRequiredService<IDeadlineReminderService>();
            Assert.Equal(3, (await service.RunOnceAsync()).Notifications);
            Assert.Equal(0, (await service.RunOnceAsync()).Notifications);
        }
        await using var final = _fixture.CreateContext();
        Assert.Equal(9, await final.StudentNotifications.CountAsync());
        Assert.Equal(2, await final.AssignmentDeadlineReminders.CountAsync(item => item.Status == "Sent"));
    }

    [Fact]
    public async Task FailedStudentNotifier_DoesNotBlockDurableReminderSubscriber()
    {
        var data = await SeedAsync();
        await using var provider = Provider(failNotifier: true);
        await using (var scope = provider.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<IAssignmentNotificationService>()
                .PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
            Assert.Equal(AssignmentNotificationDispatchCode.DeliveryFailed, result.Code);
        }
        await using (var read = _fixture.CreateContext())
        {
            Assert.Null((await read.AssignmentNotificationEvents.SingleAsync()).PublishedAt);
            Assert.Equal(2, await read.AssignmentDeadlineReminders.CountAsync());
            Assert.Equal(0, await read.StudentNotifications.CountAsync());
        }
        _clock.Advance(TimeSpan.FromHours(24));
        await using var workerScope = provider.CreateAsyncScope();
        Assert.Equal(3, (await workerScope.ServiceProvider.GetRequiredService<IDeadlineReminderService>().RunOnceAsync()).Notifications);
    }

    [Fact]
    public async Task FailedReminderSubscriber_RollsBackSchedules_AndWorkerRecoversFromCommittedSource()
    {
        var data = await SeedAsync();
        await using var provider = Provider();
        await using (var db = _fixture.CreateContext())
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE dbo.assignment_deadline_reminders ADD CONSTRAINT CK_test_block_scheduling CHECK (Status <> N'Pending');");
        await using (var scope = provider.CreateAsyncScope())
        {
            var result = await scope.ServiceProvider.GetRequiredService<IAssignmentNotificationService>()
                .PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
            Assert.Equal(AssignmentNotificationDispatchCode.DeliveryFailed, result.Code);
        }
        await using (var db = _fixture.CreateContext())
        {
            Assert.Equal(0, await db.AssignmentDeadlineReminders.CountAsync());
            Assert.Equal(3, await db.StudentNotifications.CountAsync());
            Assert.Null((await db.AssignmentNotificationEvents.SingleAsync()).PublishedAt);
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE dbo.assignment_deadline_reminders DROP CONSTRAINT CK_test_block_scheduling;");
        }
        // Worker phục hồi ngay cả khi caller chưa gọi lại PublishCreatedAsync.
        await using (var scope = provider.CreateAsyncScope())
            Assert.Equal(2, (await scope.ServiceProvider.GetRequiredService<IDeadlineReminderService>().RunOnceAsync()).ScheduledJobs);
        await using (var scope = provider.CreateAsyncScope())
            Assert.True((await scope.ServiceProvider.GetRequiredService<IAssignmentNotificationService>()
                .PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId)).Succeeded);
        await using var read = _fixture.CreateContext();
        Assert.Equal(2, await read.AssignmentDeadlineReminders.CountAsync());
        Assert.Equal(3, await read.StudentNotifications.CountAsync());
        Assert.NotNull((await read.AssignmentNotificationEvents.SingleAsync()).PublishedAt);
    }
}
