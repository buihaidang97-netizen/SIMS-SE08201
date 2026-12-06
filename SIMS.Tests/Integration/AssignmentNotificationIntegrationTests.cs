using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SIMS.Models;
using SIMS.Patterns.Observer;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes;
using SIMS.Tests.Fakes.Observer;

namespace SIMS.Tests.Integration;

[Trait("Category", "SqlServer")]
public sealed class AssignmentNotificationIntegrationTests : IClassFixture<AttendanceSqlServerFixture>
{
    private readonly AttendanceSqlServerFixture _fixture;
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 0, 0, 0, TimeSpan.Zero);
    public AssignmentNotificationIntegrationTests(AttendanceSqlServerFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task CommittedAssignment_ReadsPersistedContentAndOnlyEligibleRecipients()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using var db = _fixture.CreateContext();
        var assignment = (await db.Assignments.FindAsync(data.AssignmentId))!;
        assignment.Title = "  Bài tập đã lưu trong SQL  ";
        assignment.Deadline = new DateTime(2026, 12, 20, 23, 59, 0);
        (await db.Enrollments.SingleAsync(item => item.ClassId == data.Class.ClassId && item.UserId == data.Class.StudentIds[1])).Status = "Withdrawn";
        (await db.Users.FindAsync(data.Class.StudentIds[2]))!.Role = Roles.Teacher;
        await db.SaveChangesAsync();

        var result = await AssignmentNotificationTestFactory.Service(db, new ObserverTimeProvider(Now))
            .PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);

        Assert.True(result.Succeeded);
        Assert.Equal(1, result.RecipientCount);
        var notification = Assert.Single(await db.StudentNotifications.Where(item => item.AssignmentId == data.AssignmentId).ToListAsync());
        Assert.Equal(data.Class.StudentIds[0], notification.StudentId);
        Assert.Equal("Bài tập đã lưu trong SQL", notification.Title);
        Assert.Equal(new DateTimeOffset(2026, 12, 20, 16, 59, 0, TimeSpan.Zero), notification.DueAt);
        var snapshot = await db.AssignmentNotificationEvents.AsNoTracking().SingleAsync(item => item.AssignmentId == data.AssignmentId);
        Assert.Equal(result.EventId, snapshot.EventId);
        Assert.NotNull(snapshot.PublishedAt);
        Assert.Equal(1, await db.AssignmentNotificationRecipients.CountAsync(item => item.EventId == snapshot.EventId));
    }

    [Fact]
    public async Task RepeatedCallAcrossContexts_KeepsEventAndReadState_EvenAfterSourceChanges()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var clock = new ObserverTimeProvider(Now);
        AssignmentNotificationDispatchResult first;
        DateTimeOffset? readAt;
        await using (var db = _fixture.CreateContext())
        {
            first = await AssignmentNotificationTestFactory.Service(db, clock).PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
            var notification = await db.StudentNotifications.SingleAsync(item => item.AssignmentId == data.AssignmentId && item.StudentId == data.Class.StudentIds[0]);
            await NotificationTestData.Service(db, clock).MarkReadAsync(notification.StudentId, notification.NotificationId);
            readAt = clock.GetUtcNow();
            var assignment = (await db.Assignments.FindAsync(data.AssignmentId))!;
            assignment.Title = "Tiêu đề đã sửa sau lần phát";
            assignment.Deadline = new DateTime(2027, 1, 30);
            await AddStudentAsync(db, data.Class.ClassId);
            await db.SaveChangesAsync();
        }
        clock.Advance(TimeSpan.FromDays(30));
        await using var retryDb = _fixture.CreateContext();
        var retry = await AssignmentNotificationTestFactory.Service(retryDb, clock).PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
        Assert.True(retry.Succeeded);
        Assert.True(retry.AlreadyPublished);
        Assert.Equal(first.EventId, retry.EventId);
        Assert.Equal(3, retry.RecipientCount);
        Assert.Equal(3, await retryDb.StudentNotifications.CountAsync(item => item.AssignmentId == data.AssignmentId));
        var own = await retryDb.StudentNotifications.SingleAsync(item => item.AssignmentId == data.AssignmentId && item.StudentId == data.Class.StudentIds[0]);
        Assert.Equal("Bài tập phân tích yêu cầu", own.Title);
        Assert.Equal(readAt, own.ReadAt);
        Assert.Equal(Now, (await retryDb.AssignmentNotificationEvents.SingleAsync(item => item.AssignmentId == data.AssignmentId)).PublishedAt);
    }

    [Fact]
    public async Task ConcurrentCalls_UseOneDurableEventAndOneNotificationPerStudent()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var results = await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ =>
        {
            await using var db = _fixture.CreateContext();
            return await AssignmentNotificationTestFactory.Service(db, new ObserverTimeProvider(Now))
                .PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
        }));
        Assert.All(results, result => Assert.True(result.Succeeded, result.Code.ToString()));
        Assert.Single(results.Select(result => result.EventId).Distinct());
        await using var read = _fixture.CreateContext();
        Assert.Single(await read.AssignmentNotificationEvents.Where(item => item.AssignmentId == data.AssignmentId).ToListAsync());
        Assert.Equal(3, await read.StudentNotifications.CountAsync(item => item.AssignmentId == data.AssignmentId));
    }

    [Fact]
    public async Task PartialFailure_RetryFinishesOriginalSnapshot_WithoutAddingNewEnrollment()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var clock = new ObserverTimeProvider(Now);
        AssignmentNotificationDispatchResult failed;
        int lateStudent;
        await using (var db = _fixture.CreateContext())
        {
            var sink = new FailOnceStudentNotificationSink(NotificationTestData.Sink(db, clock), data.Class.StudentIds[1]);
            failed = await AssignmentNotificationTestFactory.Service(db, clock, [new StudentNotifier(sink)])
                .PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
            Assert.Equal(AssignmentNotificationDispatchCode.DeliveryFailed, failed.Code);
            Assert.Equal(2, await db.StudentNotifications.CountAsync(item => item.AssignmentId == data.AssignmentId));
            Assert.Null((await db.AssignmentNotificationEvents.AsNoTracking().SingleAsync(item => item.AssignmentId == data.AssignmentId)).PublishedAt);
            var assignment = (await db.Assignments.FindAsync(data.AssignmentId))!;
            assignment.Title = "Không dùng tiêu đề mới khi retry";
            assignment.Deadline = new DateTime(2027, 1, 30);
            lateStudent = await AddStudentAsync(db, data.Class.ClassId);
        }
        clock.Advance(TimeSpan.FromMinutes(1));
        await using var retryDb = _fixture.CreateContext();
        var retry = await AssignmentNotificationTestFactory.Service(retryDb, clock).PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
        Assert.True(retry.Succeeded);
        Assert.Equal(failed.EventId, retry.EventId);
        var rows = await retryDb.StudentNotifications.Where(item => item.AssignmentId == data.AssignmentId).ToListAsync();
        Assert.Equal(3, rows.Count);
        Assert.DoesNotContain(rows, item => item.StudentId == lateStudent);
        Assert.All(rows, item => Assert.Equal("Bài tập phân tích yêu cầu", item.Title));
        Assert.NotNull((await retryDb.AssignmentNotificationEvents.SingleAsync(item => item.AssignmentId == data.AssignmentId)).PublishedAt);
    }

    [Fact]
    public async Task CancellationAfterPreparation_PropagatesAndLeavesSameEventForRetry()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        using var cancellation = new CancellationTokenSource();
        var cancel = new RecordingAssignmentObserver
        {
            OnReceived = (_, token) =>
        {
            cancellation.Cancel();
            token.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
        };
        await using (var db = _fixture.CreateContext())
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => AssignmentNotificationTestFactory.Service(db, new ObserverTimeProvider(Now), [cancel])
                .PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId, cancellation.Token));
        await using var retryDb = _fixture.CreateContext();
        var snapshot = await retryDb.AssignmentNotificationEvents.AsNoTracking().SingleAsync(item => item.AssignmentId == data.AssignmentId);
        Assert.Null(snapshot.PublishedAt);
        var retry = await AssignmentNotificationTestFactory.Service(retryDb, new ObserverTimeProvider(Now)).PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
        Assert.True(retry.Succeeded);
        Assert.Equal(snapshot.EventId, retry.EventId);
    }

    [Theory]
    [InlineData("pending")]
    [InlineData("transaction")]
    [InlineData("saved-uncommitted")]
    [InlineData("ambient")]
    public async Task UnfinishedSourceUnitOfWork_IsRejectedBeforeAnyEvent(string mode)
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using var db = _fixture.CreateContext();
        var service = AssignmentNotificationTestFactory.Service(db, new ObserverTimeProvider(Now));
        AssignmentNotificationDispatchResult result;
        if (mode == "pending")
        {
            (await db.Assignments.FindAsync(data.AssignmentId))!.Title = "Not saved";
            result = await service.PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
        }
        else if (mode == "ambient")
        {
            using var ambient = new System.Transactions.TransactionScope(System.Transactions.TransactionScopeAsyncFlowOption.Enabled);
            result = await service.PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
        }
        else
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            if (mode == "saved-uncommitted")
            {
                (await db.Assignments.FindAsync(data.AssignmentId))!.Title = "Saved but not committed";
                await db.SaveChangesAsync();
            }
            result = await service.PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
            await transaction.RollbackAsync();
        }
        Assert.Equal(AssignmentNotificationDispatchCode.CommitRequired, result.Code);
        await using var read = _fixture.CreateContext();
        Assert.False(await read.AssignmentNotificationEvents.AnyAsync(item => item.AssignmentId == data.AssignmentId));
        Assert.False(await read.StudentNotifications.AnyAsync(item => item.AssignmentId == data.AssignmentId));
    }

    [Theory]
    [InlineData("other-teacher", AssignmentNotificationDispatchCode.Forbidden)]
    [InlineData("student", AssignmentNotificationDispatchCode.Forbidden)]
    [InlineData("unknown-user", AssignmentNotificationDispatchCode.Forbidden)]
    [InlineData("zero-user", AssignmentNotificationDispatchCode.Forbidden)]
    [InlineData("missing-assignment", AssignmentNotificationDispatchCode.NotFound)]
    [InlineData("invalid-id", AssignmentNotificationDispatchCode.InvalidData)]
    public async Task AuthorizationAndMissingSource_AreRejected(string scenario, AssignmentNotificationDispatchCode expected)
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using var db = _fixture.CreateContext();
        var actor = scenario switch
        {
            "other-teacher" => data.Class.OtherTeacherId,
            "student" => data.Class.StudentIds[0],
            "unknown-user" => int.MaxValue,
            "zero-user" => 0,
            _ => data.Class.TeacherId
        };
        var assignmentId = scenario == "missing-assignment" ? int.MaxValue : scenario == "invalid-id" ? 0 : data.AssignmentId;
        var result = await AssignmentNotificationTestFactory.Service(db, new ObserverTimeProvider(Now)).PublishCreatedAsync(actor, assignmentId);
        Assert.Equal(expected, result.Code);
        Assert.False(await db.AssignmentNotificationEvents.AnyAsync(item => item.AssignmentId == data.AssignmentId));
    }

    [Theory]
    [InlineData("blank-title", AssignmentNotificationDispatchCode.InvalidData)]
    [InlineData("long-title", AssignmentNotificationDispatchCode.InvalidData)]
    [InlineData("invalid-date", AssignmentNotificationDispatchCode.InvalidData)]
    [InlineData("past-deadline", AssignmentNotificationDispatchCode.Expired)]
    public async Task InvalidOrExpiredAssignment_DoesNotPrepareEvent(string scenario, AssignmentNotificationDispatchCode expected)
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using var db = _fixture.CreateContext();
        var assignment = (await db.Assignments.FindAsync(data.AssignmentId))!;
        if (scenario == "blank-title") assignment.Title = "   ";
        if (scenario == "long-title") assignment.Title = new string('x', 501);
        if (scenario == "invalid-date") assignment.Deadline = DateTime.MinValue;
        if (scenario == "past-deadline") assignment.Deadline = new DateTime(2026, 12, 1);
        await db.SaveChangesAsync();
        Assert.Equal(expected, (await AssignmentNotificationTestFactory.Service(db, new ObserverTimeProvider(Now))
            .PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId)).Code);
        Assert.False(await db.AssignmentNotificationEvents.AnyAsync(item => item.AssignmentId == data.AssignmentId));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    [InlineData(-5)]
    public async Task DeadlineConversion_UsesConfiguredOffset(int hours)
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using var db = _fixture.CreateContext();
        var deadline = new DateTime(2026, 12, 20, 23, 59, 0);
        (await db.Assignments.FindAsync(data.AssignmentId))!.Deadline = deadline;
        await db.SaveChangesAsync();
        var result = await AssignmentNotificationTestFactory.Service(db, new ObserverTimeProvider(Now), offset: TimeSpan.FromHours(hours))
            .PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
        Assert.True(result.Succeeded);
        var row = await db.AssignmentNotificationEvents.AsNoTracking().SingleAsync(item => item.AssignmentId == data.AssignmentId);
        Assert.Equal(new DateTimeOffset(deadline, TimeSpan.FromHours(hours)).ToUniversalTime(), row.DueAt);
        Assert.Equal(TimeSpan.Zero, row.DueAt.Offset);
    }

    [Fact]
    public async Task EmptyRoster_IsCompletedOnce_AndDoesNotNotifyLaterEnrollment()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using var db = _fixture.CreateContext();
        var enrollments = await db.Enrollments.Where(item => item.ClassId == data.Class.ClassId).ToListAsync();
        foreach (var enrollment in enrollments) enrollment.Status = "Withdrawn";
        await db.SaveChangesAsync();
        var service = AssignmentNotificationTestFactory.Service(db, new ObserverTimeProvider(Now));
        var first = await service.PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
        Assert.True(first.Succeeded);
        Assert.Equal(0, first.RecipientCount);
        foreach (var enrollment in enrollments) enrollment.Status = "Active";
        await db.SaveChangesAsync();
        var retry = await service.PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
        Assert.True(retry.AlreadyPublished);
        Assert.Equal(first.EventId, retry.EventId);
        Assert.Equal(0, retry.RecipientCount);
        Assert.False(await db.StudentNotifications.AnyAsync(item => item.AssignmentId == data.AssignmentId));
    }

    [Fact]
    public async Task PendingEvent_AfterDeadline_ReturnsExpiredWithoutSending()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var clock = new ObserverTimeProvider(Now);
        var failure = new RecordingAssignmentObserver { OnReceived = (_, _) => throw new InvalidOperationException("Unavailable subscriber") };
        await using var db = _fixture.CreateContext();
        var failed = await AssignmentNotificationTestFactory.Service(db, clock, [failure]).PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
        Assert.Equal(AssignmentNotificationDispatchCode.DeliveryFailed, failed.Code);
        clock.Advance(TimeSpan.FromDays(30));
        var retry = await AssignmentNotificationTestFactory.Service(db, clock).PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
        Assert.Equal(AssignmentNotificationDispatchCode.Expired, retry.Code);
        Assert.Equal(failed.EventId, retry.EventId);
        Assert.False(await db.StudentNotifications.AnyAsync(item => item.AssignmentId == data.AssignmentId));
    }

    [Fact]
    public async Task ExistingEvent_CannotBeRetargetedToAnotherClass()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var clock = new ObserverTimeProvider(Now);
        var failure = new RecordingAssignmentObserver { OnReceived = (_, _) => throw new InvalidOperationException("Unavailable subscriber") };
        await using var db = _fixture.CreateContext();
        var failed = await AssignmentNotificationTestFactory.Service(db, clock, [failure]).PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
        var oldClass = (await db.ClassRooms.FindAsync(data.Class.ClassId))!;
        var newClass = new ClassRoom { Code = Guid.NewGuid().ToString("N"), SubjectId = oldClass.SubjectId, TeacherId = data.Class.TeacherId };
        db.ClassRooms.Add(newClass);
        await db.SaveChangesAsync();
        (await db.Assignments.FindAsync(data.AssignmentId))!.ClassId = newClass.ClassId;
        await db.SaveChangesAsync();
        var result = await AssignmentNotificationTestFactory.Service(db, clock).PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
        Assert.Equal(AssignmentNotificationDispatchCode.SourceChanged, result.Code);
        Assert.Equal(failed.EventId, result.EventId);
        Assert.False(await db.StudentNotifications.AnyAsync(item => item.AssignmentId == data.AssignmentId));
    }

    [Fact]
    public async Task SubscriberFailureAfterAllDeliveries_LeavesRetryableEventAndNoDuplicateRows()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var clock = new ObserverTimeProvider(Now);
        await using var db = _fixture.CreateContext();
        var failure = new RecordingAssignmentObserver { OnReceived = (_, _) => throw new InvalidOperationException("Later subscriber failed") };
        var first = await AssignmentNotificationTestFactory.Service(db, clock,
            [new StudentNotifier(NotificationTestData.Sink(db, clock)), failure]).PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
        Assert.Equal(AssignmentNotificationDispatchCode.DeliveryFailed, first.Code);
        Assert.Equal(3, await db.StudentNotifications.CountAsync(item => item.AssignmentId == data.AssignmentId));
        var retry = await AssignmentNotificationTestFactory.Service(db, clock).PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
        Assert.True(retry.Succeeded);
        Assert.Equal(first.EventId, retry.EventId);
        Assert.Equal(3, await db.StudentNotifications.CountAsync(item => item.AssignmentId == data.AssignmentId));
    }

    [Fact]
    public async Task IntegrationToRealCookieInbox_StudentCanReadWithoutReplayResettingReadState()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using (var db = _fixture.CreateContext())
            Assert.True((await AssignmentNotificationTestFactory.Service(db, new ObserverTimeProvider(Now))
                .PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId)).Succeeded);
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        static string Token(string html) => WebUtility.HtmlDecode(Regex.Match(html,
            "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        var login = await client.GetStringAsync("/Login");
        var loggedIn = await client.PostAsync("/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Login.Email"] = data.StudentEmail,
            ["Login.Password"] = "test-password-123",
            ["__RequestVerificationToken"] = Token(login)
        }));
        Assert.Equal(HttpStatusCode.Redirect, loggedIn.StatusCode);
        var inbox = await client.GetStringAsync("/Notifications");
        Assert.Contains("Bài tập phân tích yêu cầu", WebUtility.HtmlDecode(inbox));
        Assert.Contains("data-unread-count>1", inbox);
        var id = Regex.Match(inbox, "name=\"notificationId\" value=\"(\\d+)\"").Groups[1].Value;
        Assert.NotEmpty(id);
        var marked = await client.PostAsync("/Notifications/MarkRead", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["notificationId"] = id,
            ["__RequestVerificationToken"] = Token(inbox)
        }));
        Assert.Equal(HttpStatusCode.Redirect, marked.StatusCode);
        await using (var db = _fixture.CreateContext())
            Assert.True((await AssignmentNotificationTestFactory.Service(db, new ObserverTimeProvider(Now))
                .PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId)).AlreadyPublished);
        Assert.Contains("data-unread-count>0", await client.GetStringAsync("/Notifications"));
    }

    [Fact]
    public async Task StorageFailure_DoesNotReportSuccess_AndCancellationBeforePreparationHasNoEffect()
    {
        await using var db = _fixture.CreateContext();
        var connection = new SqlConnectionStringBuilder(db.Database.GetConnectionString()) { InitialCatalog = $"SIMS_Missing_{Guid.NewGuid():N}" };
        db.Database.SetConnectionString(connection.ConnectionString);
        var service = AssignmentNotificationTestFactory.Service(db, new ObserverTimeProvider(Now));
        Assert.Equal(AssignmentNotificationDispatchCode.StorageUnavailable, (await service.PublishCreatedAsync(1, 1)).Code);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.PublishCreatedAsync(1, 1, cancelled.Token));
    }

    [Fact]
    public async Task EventAndRecipientWriteFailure_RollsBackWholeSnapshot()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using var db = _fixture.CreateContext();
        var repository = AssignmentNotificationTestFactory.Repository(db);
        var snapshot = new AssignmentNotificationEventDto(Guid.NewGuid(), data.AssignmentId, data.Class.ClassId,
            "Atomic snapshot", Now, Now.AddDays(1), [data.Class.StudentIds[0], int.MaxValue]);
        await using (var transaction = await repository.BeginPreparationAsync())
            await Assert.ThrowsAsync<SIMS.Exceptions.NotificationStorageException>(() => repository.AddEventAsync(snapshot));
        await using var read = _fixture.CreateContext();
        Assert.False(await read.AssignmentNotificationEvents.AnyAsync(item => item.AssignmentId == data.AssignmentId));
        Assert.False(await read.AssignmentNotificationRecipients.AnyAsync(item => item.EventId == snapshot.EventId));
        Assert.True(await read.Assignments.AnyAsync(item => item.AssignmentId == data.AssignmentId));
    }

    [Fact]
    public async Task SchemaUpgrade_CanRunTwice_PreservingSnapshotsNotificationsAndBusinessData()
    {
        var fixture = new AttendanceSqlServerFixture();
        await fixture.InitializeAsync();
        try
        {
            var data = await NotificationTestData.SeedAsync(fixture);
            await using var db = fixture.CreateContext();
            var usersBefore = await db.Users.CountAsync();
            var assignmentsBefore = await db.Assignments.CountAsync();
            await db.Database.ExecuteSqlRawAsync("DROP TABLE dbo.assignment_notification_recipients; DROP TABLE dbo.assignment_notification_events;");
            var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "CreateAssignmentNotificationEvents.sql"));
            await db.Database.ExecuteSqlRawAsync(script);
            var result = await AssignmentNotificationTestFactory.Service(db, new ObserverTimeProvider(Now))
                .PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
            Assert.True(result.Succeeded);
            var notification = await db.StudentNotifications.SingleAsync(item => item.AssignmentId == data.AssignmentId && item.StudentId == data.Class.StudentIds[0]);
            await NotificationTestData.Service(db, new ObserverTimeProvider(Now)).MarkReadAsync(notification.StudentId, notification.NotificationId);
            await db.Database.ExecuteSqlRawAsync(script);
            db.ChangeTracker.Clear();
            var retry = await AssignmentNotificationTestFactory.Service(db, new ObserverTimeProvider(Now))
                .PublishCreatedAsync(data.Class.TeacherId, data.AssignmentId);
            Assert.True(retry.AlreadyPublished);
            Assert.Equal(result.EventId, retry.EventId);
            Assert.Equal(3, await db.AssignmentNotificationRecipients.CountAsync());
            Assert.Equal(3, await db.StudentNotifications.CountAsync());
            Assert.Equal(Now, (await db.StudentNotifications.FindAsync(notification.NotificationId))!.ReadAt);
            Assert.Equal(usersBefore, await db.Users.CountAsync());
            Assert.Equal(assignmentsBefore, await db.Assignments.CountAsync());
            db.AssignmentNotificationEvents.Add(new AssignmentNotificationEvent
            {
                EventId = Guid.NewGuid(),
                AssignmentId = data.AssignmentId,
                ClassRoomId = data.Class.ClassId,
                Title = "Duplicate creation event",
                CreatedAt = Now,
                DueAt = Now.AddDays(1)
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
        finally { await fixture.DisposeAsync(); }
    }

    private static async Task<int> AddStudentAsync(SIMS.SimsDB.SimsDbContext db, int classId)
    {
        var student = new User { Role = Roles.Student, FullName = "Late enrollee", Email = $"late-{Guid.NewGuid():N}@test.invalid" };
        db.Users.Add(student);
        await db.SaveChangesAsync();
        db.Enrollments.Add(new Enrollment { ClassId = classId, UserId = student.UserId });
        await db.SaveChangesAsync();
        return student.UserId;
    }
}
