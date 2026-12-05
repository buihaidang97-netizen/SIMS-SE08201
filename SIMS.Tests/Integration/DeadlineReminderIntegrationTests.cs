using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SIMS.Exceptions;
using SIMS.Models;
using SIMS.Patterns.Observer;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes;
using SIMS.Tests.Fakes.Observer;

namespace SIMS.Tests.Integration;

[Trait("Category", "SqlServer")]
public sealed class DeadlineReminderIntegrationTests : IAsyncLifetime
{
    // Worker quét cả database: mỗi test dùng database riêng để kiểm chứng số lượng thực.
    private readonly AttendanceSqlServerFixture _fixture = new();
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Due = Now.AddHours(48);

    public Task InitializeAsync() => _fixture.InitializeAsync();
    public Task DisposeAsync() => _fixture.DisposeAsync();

    private static DeadlineReminderService Service(SimsDbContext db, DateTimeOffset now, int batch = 100, int offset = 7)
        => new(new DeadlineReminderRepository(db, NullLogger<DeadlineReminderRepository>.Instance), new ObserverTimeProvider(now),
            Options.Create(new AssignmentNotificationOptions { DeadlineUtcOffset = TimeSpan.FromHours(offset) }),
            Options.Create(new DeadlineReminderOptions { MaxDeliveriesPerCycle = batch }));

    private async Task<NotificationScenario> SeedAsync(DateTimeOffset? due = null, DateTimeOffset? created = null)
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using var db = _fixture.CreateContext();
        (await db.Assignments.FindAsync(data.AssignmentId))!.Deadline = (due ?? Due).ToOffset(TimeSpan.FromHours(7)).DateTime;
        await db.SaveChangesAsync();
        Assert.True((await AssignmentNotificationTestFactory.Service(db, new ObserverTimeProvider(created ?? Now))
            .PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId)).Succeeded);
        return data;
    }

    private async Task<DeadlineReminderCycleResult> RunAsync(DateTimeOffset now, int batch = 100)
    {
        await using var db = _fixture.CreateContext();
        return await Service(db, now, batch).RunOnceAsync();
    }

    [Fact]
    public async Task TwoMilestones_ExactBoundariesAndRestart_DoNotDuplicateOrResetReadState()
    {
        var data = await SeedAsync();
        var scheduled = await RunAsync(Now);
        Assert.Equal(2, scheduled.ScheduledJobs);
        Assert.Equal(0, scheduled.Notifications);
        Assert.Equal(0, (await RunAsync(Due.AddHours(-24).AddTicks(-1))).Notifications);
        var first = await RunAsync(Due.AddHours(-24));
        Assert.Equal(1, first.SentJobs);
        Assert.Equal(3, first.Notifications);
        DateTimeOffset readAt = Due.AddHours(-23);
        await using (var db = _fixture.CreateContext())
        {
            var notification = await db.StudentNotifications.SingleAsync(item => item.AssignmentId == data.AssignmentId
                && item.StudentId == data.Class.StudentIds[0] && item.Kind == AssignmentNotificationKind.DeadlineReminder24Hours);
            Assert.True((await NotificationTestData.Service(db, new ObserverTimeProvider(readAt))
                .MarkReadAsync(notification.StudentId, notification.NotificationId)).Succeeded);
        }
        Assert.Equal(0, (await RunAsync(readAt)).Notifications);
        Assert.Equal(0, (await RunAsync(Due.AddHours(-2).AddTicks(-1))).Notifications);
        var second = await RunAsync(Due.AddHours(-2));
        Assert.Equal(1, second.SentJobs);
        Assert.Equal(3, second.Notifications);
        Assert.Equal(0, (await RunAsync(Due.AddHours(-1))).Notifications);
        await using var read = _fixture.CreateContext();
        var reminders = await read.StudentNotifications.Where(item => item.Kind != AssignmentNotificationKind.AssignmentCreated).ToListAsync();
        Assert.Equal(6, reminders.Count);
        Assert.Equal(2, reminders.Select(item => item.EventId).Distinct().Count());
        Assert.Equal(readAt, reminders.Single(item => item.StudentId == data.Class.StudentIds[0]
            && item.Kind == AssignmentNotificationKind.DeadlineReminder24Hours).ReadAt);
        Assert.Equal(2, await read.AssignmentDeadlineReminders.CountAsync(item => item.Status == "Sent"));
    }

    [Theory]
    [InlineData(24, 1, 0)]
    [InlineData(3, 1, 0)]
    [InlineData(2, 0, 1)]
    [InlineData(1, 0, 1)]
    [InlineData(0, 0, 0)]
    [InlineData(-1, 0, 0)]
    public async Task FirstWorkerRunAfterDowntime_SendsOnlyCurrentMilestone(int hoursLeft, int dayJobs, int hourJobs)
    {
        await SeedAsync();
        await RunAsync(Due.AddHours(-hoursLeft));
        await using var db = _fixture.CreateContext();
        Assert.Equal(dayJobs * 3, await db.StudentNotifications.CountAsync(item => item.Kind == AssignmentNotificationKind.DeadlineReminder24Hours));
        Assert.Equal(hourJobs * 3, await db.StudentNotifications.CountAsync(item => item.Kind == AssignmentNotificationKind.DeadlineReminder2Hours));
    }

    [Theory]
    [InlineData(12, 1)]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    public async Task AssignmentCreatedAfterMilestone_DoesNotSendLateReminder(int hoursUntilDue, int expectedTwoHourJobs)
    {
        var due = Now.AddHours(hoursUntilDue);
        await SeedAsync(due);
        await RunAsync(Now);
        await RunAsync(due.AddHours(-1));
        await using var db = _fixture.CreateContext();
        Assert.Equal(0, await db.StudentNotifications.CountAsync(item => item.Kind == AssignmentNotificationKind.DeadlineReminder24Hours));
        Assert.Equal(expectedTwoHourJobs * 3, await db.StudentNotifications.CountAsync(item => item.Kind == AssignmentNotificationKind.DeadlineReminder2Hours));
    }

    [Fact]
    public async Task ChangedDeadline_CancelsOldSchedules_UsesNewDeadlineAndCurrentTitle()
    {
        var data = await SeedAsync();
        await RunAsync(Now);
        var newDue = Due.AddDays(3);
        await using (var db = _fixture.CreateContext())
        {
            var assignment = (await db.Assignments.FindAsync(data.AssignmentId))!;
            assignment.Deadline = newDue.ToOffset(TimeSpan.FromHours(7)).DateTime;
            assignment.Title = "Bài tập cập nhật hạn";
            await db.SaveChangesAsync();
        }
        var changed = await RunAsync(Due.AddHours(-24));
        Assert.Equal(2, changed.CancelledJobs);
        Assert.Equal(2, changed.ScheduledJobs);
        Assert.Equal(0, changed.Notifications);
        Assert.Equal(3, (await RunAsync(newDue.AddHours(-24))).Notifications);
        await using var read = _fixture.CreateContext();
        var reminders = await read.StudentNotifications.Where(item => item.Kind == AssignmentNotificationKind.DeadlineReminder24Hours).ToListAsync();
        Assert.All(reminders, item => { Assert.Equal(newDue, item.DueAt); Assert.Equal("Bài tập cập nhật hạn", item.Title); });
    }

    [Fact]
    public async Task ShortenedDeadline_InsideTwoHourWindow_DoesNotBurstBothReminders()
    {
        var data = await SeedAsync();
        await RunAsync(Now);
        var now = Now.AddHours(10);
        await using (var db = _fixture.CreateContext())
        {
            (await db.Assignments.FindAsync(data.AssignmentId))!.Deadline = now.AddHours(1).ToOffset(TimeSpan.FromHours(7)).DateTime;
            await db.SaveChangesAsync();
        }
        Assert.Equal(3, (await RunAsync(now)).Notifications);
        await using var read = _fixture.CreateContext();
        Assert.Equal(0, await read.StudentNotifications.CountAsync(item => item.Kind == AssignmentNotificationKind.DeadlineReminder24Hours));
        Assert.Equal(3, await read.StudentNotifications.CountAsync(item => item.Kind == AssignmentNotificationKind.DeadlineReminder2Hours));
    }

    [Fact]
    public async Task CurrentRoster_ExcludesWithdrawnAndChangedRoles_IncludesNewEnrollment()
    {
        var data = await SeedAsync();
        await RunAsync(Now);
        int lateId;
        await using (var db = _fixture.CreateContext())
        {
            (await db.Enrollments.SingleAsync(item => item.ClassId == data.Class.ClassId && item.UserId == data.Class.StudentIds[0])).Status = "Withdrawn";
            (await db.Users.FindAsync(data.Class.StudentIds[1]))!.Role = "STUDENT ";
            var late = new User { Email = $"{Guid.NewGuid():N}@test.invalid", FullName = "Late student", Role = Roles.Student };
            db.Users.Add(late);
            await db.SaveChangesAsync();
            lateId = late.UserId;
            db.Enrollments.Add(new() { ClassId = data.Class.ClassId, UserId = lateId, Status = "Active" });
            await db.SaveChangesAsync();
        }
        Assert.Equal(2, (await RunAsync(Due.AddHours(-24))).Notifications);
        await using var read = _fixture.CreateContext();
        var ids = await read.StudentNotifications.Where(item => item.Kind == AssignmentNotificationKind.DeadlineReminder24Hours)
            .Select(item => item.StudentId).ToListAsync();
        Assert.Equal(new[] { data.Class.StudentIds[2], lateId }.Order(), ids.Order());
    }

    [Fact]
    public async Task EmptyRoster_CompletesJob_AndDoesNotNotifyLateEnrollmentForOldMilestone()
    {
        var data = await SeedAsync();
        await using (var db = _fixture.CreateContext())
            await db.Enrollments.Where(item => item.ClassId == data.Class.ClassId).ExecuteUpdateAsync(set => set.SetProperty(item => item.Status, "Withdrawn"));
        var first = await RunAsync(Due.AddHours(-24));
        Assert.Equal(1, first.SentJobs);
        Assert.Equal(0, first.Notifications);
        await using (var db = _fixture.CreateContext())
            await db.Enrollments.Where(item => item.ClassId == data.Class.ClassId).ExecuteUpdateAsync(set => set.SetProperty(item => item.Status, "Active"));
        Assert.Equal(0, (await RunAsync(Due.AddHours(-23))).Notifications);
        Assert.Equal(3, (await RunAsync(Due.AddHours(-2))).Notifications);
    }

    [Fact]
    public async Task ConcurrentWorkers_CreateOnePairAndOneDeliveryPerStudent()
    {
        await SeedAsync();
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(_ => RunAsync(Due.AddHours(-24))));
        Assert.Equal(3, results.Sum(item => item.Notifications));
        Assert.Equal(2, results.Sum(item => item.ScheduledJobs));
        await using var read = _fixture.CreateContext();
        Assert.Equal(2, await read.AssignmentDeadlineReminders.CountAsync());
        Assert.Equal(3, await read.StudentNotifications.CountAsync(item => item.Kind == AssignmentNotificationKind.DeadlineReminder24Hours));
    }

    [Fact]
    public async Task DeliveryFailure_RollsBackAllRecipientsAndSentMarker_ThenNewContextRetries()
    {
        await SeedAsync();
        await RunAsync(Now);
        await using (var db = _fixture.CreateContext())
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE dbo.student_notifications ADD CONSTRAINT CK_test_reject_reminders CHECK (Kind = N'AssignmentCreated');");
            await Assert.ThrowsAsync<NotificationStorageException>(() => Service(db, Due.AddHours(-24)).RunOnceAsync());
            Assert.Equal(0, await db.StudentNotifications.CountAsync(item => item.Kind != AssignmentNotificationKind.AssignmentCreated));
            Assert.Equal(2, await db.AssignmentDeadlineReminders.CountAsync(item => item.Status == "Pending"));
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE dbo.student_notifications DROP CONSTRAINT CK_test_reject_reminders;");
        }
        Assert.Equal(3, (await RunAsync(Due.AddHours(-24))).Notifications);
    }

    [Fact]
    public async Task MissingSource_CancelsPendingSchedules_WithoutDeletingBusinessData()
    {
        var data = await SeedAsync();
        await RunAsync(Now);
        await using (var db = _fixture.CreateContext())
        {
            await db.AssignmentNotificationRecipients.ExecuteDeleteAsync();
            await db.AssignmentNotificationEvents.ExecuteDeleteAsync();
        }
        Assert.Equal(2, (await RunAsync(Due.AddHours(-24))).CancelledJobs);
        await using var read = _fixture.CreateContext();
        Assert.True(await read.Assignments.AnyAsync(item => item.AssignmentId == data.AssignmentId));
        Assert.Equal(0, await read.StudentNotifications.CountAsync(item => item.Kind != AssignmentNotificationKind.AssignmentCreated));
    }

    [Fact]
    public async Task ExpiredPendingSchedules_AreCancelledWithoutSending()
    {
        await SeedAsync();
        await RunAsync(Now);
        var expired = await RunAsync(Due);
        Assert.Equal(2, expired.CancelledJobs);
        Assert.Equal(0, expired.Notifications);
    }

    [Fact]
    public async Task MovingAssignmentToAnotherClass_CancelsOldSchedules()
    {
        var data = await SeedAsync();
        await RunAsync(Now);
        var other = await _fixture.SeedAsync();
        await using (var db = _fixture.CreateContext())
        {
            (await db.Assignments.FindAsync(data.AssignmentId))!.ClassId = other.ClassId;
            await db.SaveChangesAsync();
        }
        var changed = await RunAsync(Due.AddHours(-24));
        Assert.Equal(2, changed.CancelledJobs);
        Assert.Equal(0, changed.Notifications);
    }

    [Fact]
    public async Task BatchLimit_LeavesOtherJobsPendingUntilNextCycle()
    {
        await SeedAsync();
        await SeedAsync();
        var first = await RunAsync(Due.AddHours(-24), batch: 1);
        Assert.Equal(1, first.SentJobs);
        Assert.Equal(3, first.Notifications);
        Assert.Equal(3, (await RunAsync(Due.AddHours(-24), batch: 1)).Notifications);
        Assert.Equal(0, (await RunAsync(Due.AddHours(-24), batch: 1)).Notifications);
    }

    [Fact]
    public async Task CancelledToken_DoesNotConsumeSchedules_AndCanRetry()
    {
        await SeedAsync();
        await RunAsync(Now);
        await using var db = _fixture.CreateContext();
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service(db, Due.AddHours(-24)).RunOnceAsync(cancellation.Token));
        Assert.Equal(3, (await RunAsync(Due.AddHours(-24))).Notifications);
    }

    [Fact]
    public async Task NoIntegrationEvent_DoesNotScheduleOrNotifySeedAssignments()
    {
        await NotificationTestData.SeedAsync(_fixture);
        var result = await RunAsync(Now);
        Assert.Equal(0, result.ScheduledJobs);
        Assert.Equal(0, result.Notifications);
    }

    [Fact]
    public async Task SchemaUpgrade_FromLegacyKindConstraint_IsRepeatableAndPreservesReadState()
    {
        var data = await SeedAsync();
        await using var db = _fixture.CreateContext();
        var own = await db.StudentNotifications.FirstAsync();
        own.ReadAt = Now;
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync("DROP TABLE dbo.assignment_deadline_reminders; ALTER TABLE dbo.student_notifications DROP CONSTRAINT CK_student_notifications_Kind; ALTER TABLE dbo.student_notifications ADD CONSTRAINT CK_student_notifications_Kind CHECK (Kind IN (N'AssignmentCreated', N'DeadlineReminder'));");
        var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "CreateAssignmentDeadlineReminders.sql"));
        await db.Database.ExecuteSqlRawAsync(script);
        Assert.Equal(3, (await Service(db, Due.AddHours(-24)).RunOnceAsync()).Notifications);
        await db.Database.ExecuteSqlRawAsync(script);
        Assert.Equal(0, (await Service(db, Due.AddHours(-23)).RunOnceAsync()).Notifications);
        Assert.Equal(6, await db.StudentNotifications.CountAsync());
        Assert.Equal(Now, (await db.StudentNotifications.AsNoTracking().SingleAsync(item => item.NotificationId == own.NotificationId)).ReadAt);
        Assert.True(await db.Assignments.AnyAsync(item => item.AssignmentId == data.AssignmentId));
        Assert.Equal(2, await db.AssignmentDeadlineReminders.CountAsync());
    }

    [Fact]
    public async Task RealCookieInbox_ShowsDistinctReminderLabelsAndReadActions()
    {
        var data = await SeedAsync();
        await RunAsync(Due.AddHours(-24));
        await RunAsync(Due.AddHours(-2));
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        static string Token(string html) => WebUtility.HtmlDecode(Regex.Match(html,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        var login = await client.GetStringAsync("/Login");
        var result = await client.PostAsync("/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Login.Email"] = data.StudentEmail,
            ["Login.Password"] = "test-password-123",
            ["__RequestVerificationToken"] = Token(login)
        }));
        Assert.Equal(HttpStatusCode.Redirect, result.StatusCode);
        var inbox = await client.GetStringAsync("/Notifications");
        var decoded = WebUtility.HtmlDecode(inbox);
        Assert.Contains("Nhắc trước 24 giờ", decoded);
        Assert.Contains("Nhắc trước 2 giờ", decoded);
        Assert.Contains("data-unread-count>3", inbox);
        await client.PostAsync("/Notifications/MarkAllRead", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = Token(inbox)
        }));
        Assert.Contains("data-unread-count>0", await client.GetStringAsync("/Notifications"));
    }

    [Fact]
    public async Task CancellationDuringSave_RollsBackDeliveriesAndLeavesSchedulesRetryable()
    {
        await SeedAsync();
        await RunAsync(Now);
        using var cancellation = new CancellationTokenSource();
        await using var original = _fixture.CreateContext();
        var options = new DbContextOptionsBuilder<SimsDbContext>().UseSqlServer(original.Database.GetConnectionString())
            .AddInterceptors(new CancelBeforeSave(cancellation)).Options;
        await using (var interrupted = new SimsDbContext(options))
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Service(interrupted, Due.AddHours(-24)).RunOnceAsync(cancellation.Token));
        Assert.Equal(2, await original.AssignmentDeadlineReminders.CountAsync(item => item.Status == "Pending"));
        Assert.Equal(0, await original.StudentNotifications.CountAsync(item => item.Kind != AssignmentNotificationKind.AssignmentCreated));
        Assert.Equal(3, (await RunAsync(Due.AddHours(-24))).Notifications);
    }

    [Fact]
    public async Task RestoringPreviousDeadline_DoesNotResendCompletedMilestone()
    {
        var data = await SeedAsync();
        await RunAsync(Due.AddHours(-24));
        await using (var db = _fixture.CreateContext())
        {
            (await db.Assignments.FindAsync(data.AssignmentId))!.Deadline = Due.AddDays(2).ToOffset(TimeSpan.FromHours(7)).DateTime;
            await db.SaveChangesAsync();
        }
        await RunAsync(Due.AddHours(-23));
        await using (var db = _fixture.CreateContext())
        {
            (await db.Assignments.FindAsync(data.AssignmentId))!.Deadline = Due.ToOffset(TimeSpan.FromHours(7)).DateTime;
            await db.SaveChangesAsync();
        }
        Assert.Equal(0, (await RunAsync(Due.AddHours(-22))).Notifications);
        Assert.Equal(3, (await RunAsync(Due.AddHours(-2))).Notifications);
        await using var read = _fixture.CreateContext();
        Assert.Equal(3, await read.StudentNotifications.CountAsync(item => item.Kind == AssignmentNotificationKind.DeadlineReminder24Hours));
    }

    [Fact]
    public async Task InvalidSourceContent_CancelsSchedules_InsteadOfFailingOtherAssignments()
    {
        var invalid = await SeedAsync();
        await SeedAsync();
        await RunAsync(Now);
        await using (var db = _fixture.CreateContext())
        {
            (await db.Assignments.FindAsync(invalid.AssignmentId))!.Title = " ";
            await db.SaveChangesAsync();
        }
        var result = await RunAsync(Due.AddHours(-24));
        Assert.Equal(2, result.CancelledJobs);
        Assert.Equal(3, result.Notifications);
    }

    [Fact]
    public async Task ConfiguredUtcDeadline_DoesNotUseMachineTimezone()
    {
        var data = await SeedAsync();
        await using var db = _fixture.CreateContext();
        (await db.Assignments.FindAsync(data.AssignmentId))!.Deadline = Due.UtcDateTime;
        await db.SaveChangesAsync();
        Assert.Equal(3, (await Service(db, Due.AddHours(-24), offset: 0).RunOnceAsync()).Notifications);
        Assert.All(await db.AssignmentDeadlineReminders.ToListAsync(), item => Assert.Equal(Due, item.DueAt));
    }

    private sealed class CancelBeforeSave(CancellationTokenSource cancellation) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
            InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            cancellation.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            return ValueTask.FromResult(result);
        }
    }
}
