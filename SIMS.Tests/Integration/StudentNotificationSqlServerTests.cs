using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SIMS.Models;
using SIMS.Patterns.Observer;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes;
using SIMS.Tests.Fakes.Observer;

namespace SIMS.Tests.Integration;

[Trait("Category", "SqlServer")]
public sealed class StudentNotificationSqlServerTests : IClassFixture<AttendanceSqlServerFixture>
{
    private readonly AttendanceSqlServerFixture _fixture;
    public StudentNotificationSqlServerTests(AttendanceSqlServerFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Sink_PersistsAcrossContexts_AndReplayPreservesReadStateAndCreationTime()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var message = data.Message();
        var clock = new ObserverTimeProvider(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero));
        await using (var db = _fixture.CreateContext())
            await NotificationTestData.Sink(db, clock).DeliverAsync(message);
        DateTimeOffset? readAt;
        await using (var db = _fixture.CreateContext())
        {
            var row = await db.StudentNotifications.SingleAsync(item => item.EventId == message.EventId);
            clock.Advance(TimeSpan.FromMinutes(10));
            Assert.True((await NotificationTestData.Service(db, clock).MarkReadAsync(message.StudentId, row.NotificationId)).Succeeded);
            db.ChangeTracker.Clear();
            readAt = (await db.StudentNotifications.FindAsync(row.NotificationId))!.ReadAt;
            // Việc rút lớp không khiến replay cùng sự kiện tạo lại thông báo cũ.
            (await db.Enrollments.SingleAsync(item => item.ClassId == data.Class.ClassId && item.UserId == message.StudentId)).Status = "Withdrawn";
            await db.SaveChangesAsync();
        }
        clock.Advance(TimeSpan.FromHours(1));
        await using (var db = _fixture.CreateContext())
            await NotificationTestData.Sink(db, clock).DeliverAsync(message);
        await using var read = _fixture.CreateContext();
        var stored = Assert.Single(await read.StudentNotifications.Where(item => item.EventId == message.EventId).ToListAsync());
        Assert.Equal(message.Title, stored.Title);
        Assert.Equal(message.DueAt, stored.DueAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 5, 0, 0, 0, TimeSpan.Zero), stored.CreatedAt);
        Assert.Equal(readAt, stored.ReadAt);
    }

    [Fact]
    public async Task ConcurrentDelivery_CreatesExactlyOneNotification()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var message = data.Message();
        await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ =>
        {
            await using var db = _fixture.CreateContext();
            await NotificationTestData.Sink(db).DeliverAsync(message);
        }));
        await using var read = _fixture.CreateContext();
        Assert.Equal(1, await read.StudentNotifications.CountAsync(item => item.EventId == message.EventId));
    }

    [Fact]
    public async Task SameKeyWithDifferentContent_IsRejectedWithoutOverwrite()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var message = data.Message();
        await using var db = _fixture.CreateContext();
        var sink = NotificationTestData.Sink(db);
        await sink.DeliverAsync(message);
        await Assert.ThrowsAsync<InvalidOperationException>(() => sink.DeliverAsync(message with { Title = "Nội dung khác" }));
        Assert.Equal(message.Title, (await db.StudentNotifications.SingleAsync(item => item.EventId == message.EventId)).Title);
    }

    [Fact]
    public async Task DifferentKindsAndRecipients_HaveIndependentKeys()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var message = data.Message();
        await using var db = _fixture.CreateContext();
        var sink = NotificationTestData.Sink(db);
        await sink.DeliverAsync(message);
        await sink.DeliverAsync(message with { Kind = AssignmentNotificationKind.DeadlineReminder });
        await sink.DeliverAsync(message with { StudentId = data.Class.StudentIds[1] });
        Assert.Equal(3, await db.StudentNotifications.CountAsync(item => item.EventId == message.EventId));
    }

    [Theory]
    [InlineData("role")]
    [InlineData("withdrawn")]
    [InlineData("lowercase")]
    [InlineData("wrong-class")]
    public async Task InvalidRecipientOrAssignmentRelationship_DoesNotStore(string invalid)
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var message = data.Message();
        await using var db = _fixture.CreateContext();
        if (invalid == "role") (await db.Users.FindAsync(message.StudentId))!.Role = Roles.Teacher;
        if (invalid is "withdrawn" or "lowercase")
            (await db.Enrollments.SingleAsync(item => item.ClassId == data.Class.ClassId && item.UserId == message.StudentId)).Status = invalid == "withdrawn" ? "Withdrawn" : "active";
        if (invalid == "wrong-class") message = message with { ClassRoomId = int.MaxValue };
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => NotificationTestData.Sink(db).DeliverAsync(message));
        Assert.Empty(await db.StudentNotifications.Where(item => item.EventId == message.EventId).ToListAsync());
    }

    [Theory]
    [InlineData("event")]
    [InlineData("kind")]
    [InlineData("title")]
    public async Task InvalidPayload_IsRejected(string invalid)
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var message = data.Message();
        message = invalid switch
        {
            "event" => message with { EventId = Guid.Empty },
            "kind" => message with { Kind = (AssignmentNotificationKind)999 },
            _ => message with { Title = new string('x', 501) }
        };
        await using var db = _fixture.CreateContext();
        await Assert.ThrowsAsync<ArgumentException>(() => NotificationTestData.Sink(db).DeliverAsync(message));
    }

    [Fact]
    public async Task Inbox_PaginatesInStableOrder_AndNeverIncludesAnotherStudentsCountsOrItems()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var now = DateTimeOffset.UtcNow;
        await using var db = _fixture.CreateContext();
        db.StudentNotifications.AddRange(Enumerable.Range(0, 21).Select(index => new StudentNotification
        {
            EventId = Guid.NewGuid(),
            AssignmentId = data.AssignmentId,
            ClassRoomId = data.Class.ClassId,
            StudentId = data.Class.StudentIds[0],
            Kind = AssignmentNotificationKind.AssignmentCreated,
            Title = $"Notification {index}",
            DueAt = now.AddDays(1),
            CreatedAt = now,
            ReadAt = index < 11 ? now : null
        }));
        await db.SaveChangesAsync();
        await NotificationTestData.Sink(db).DeliverAsync(data.Message(studentIndex: 1) with { Title = "PRIVATE OTHER STUDENT" });
        var service = NotificationTestData.Service(db);
        var first = (await service.GetInboxAsync(data.Class.StudentIds[0], false, 1)).Data!;
        var second = (await service.GetInboxAsync(data.Class.StudentIds[0], false, 2)).Data!;
        var unread = (await service.GetInboxAsync(data.Class.StudentIds[0], true, int.MaxValue)).Data!;
        Assert.Equal((21, 10, 20, 2), (first.TotalCount, first.UnreadCount, first.Items.Count, first.TotalPages));
        Assert.Single(second.Items);
        Assert.True(first.Items.Last().NotificationId > second.Items[0].NotificationId);
        Assert.DoesNotContain(first.Items, item => item.Title.Contains("PRIVATE"));
        Assert.Equal(10, unread.Items.Count);
        Assert.Equal(1, unread.Page);
        Assert.All(unread.Items, item => Assert.Null(item.ReadAt));
    }

    [Fact]
    public async Task ReadActions_AreOwnerScopedAndIdempotent_AndKeepPreviouslyReadTimestamps()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var own = data.Message();
        var other = data.Message(studentIndex: 1);
        var clock = new ObserverTimeProvider(DateTimeOffset.UtcNow);
        await using var db = _fixture.CreateContext();
        await NotificationTestData.Sink(db, clock).DeliverAsync(own);
        await NotificationTestData.Sink(db, clock).DeliverAsync(other);
        var ownId = (await db.StudentNotifications.SingleAsync(item => item.EventId == own.EventId)).NotificationId;
        var otherId = (await db.StudentNotifications.SingleAsync(item => item.EventId == other.EventId)).NotificationId;
        var service = NotificationTestData.Service(db, clock);
        Assert.Equal(NotificationResultCode.NotFound, (await service.MarkReadAsync(own.StudentId, otherId)).Code);
        Assert.Equal(NotificationResultCode.NotFound, (await service.MarkReadAsync(own.StudentId, long.MaxValue)).Code);
        Assert.True((await service.MarkReadAsync(own.StudentId, ownId)).Succeeded);
        var firstRead = clock.GetUtcNow();
        clock.Advance(TimeSpan.FromHours(1));
        Assert.True((await service.MarkReadAsync(own.StudentId, ownId)).Succeeded);
        Assert.Equal(0, (await service.MarkAllReadAsync(own.StudentId)).Data);
        db.ChangeTracker.Clear();
        Assert.Equal(firstRead, (await db.StudentNotifications.FindAsync(ownId))!.ReadAt);
        Assert.Null((await db.StudentNotifications.FindAsync(otherId))!.ReadAt);
        Assert.Equal(1, (await service.MarkAllReadAsync(other.StudentId)).Data);
        Assert.Equal(0, (await service.GetInboxAsync(other.StudentId, true, 1)).Data!.UnreadCount);
    }

    [Fact]
    public async Task CookieRoleIsNotEnough_WhenDatabaseRoleChanges()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using var db = _fixture.CreateContext();
        var message = data.Message();
        await NotificationTestData.Sink(db).DeliverAsync(message);
        var id = (await db.StudentNotifications.SingleAsync(item => item.EventId == message.EventId)).NotificationId;
        (await db.Users.FindAsync(message.StudentId))!.Role = Roles.Teacher;
        await db.SaveChangesAsync();
        var service = NotificationTestData.Service(db);
        Assert.Equal(NotificationResultCode.Forbidden, (await service.GetInboxAsync(message.StudentId, false, 1)).Code);
        Assert.Equal(NotificationResultCode.Forbidden, (await service.MarkReadAsync(message.StudentId, id)).Code);
        Assert.Equal(NotificationResultCode.Forbidden, (await service.MarkAllReadAsync(message.StudentId)).Code);
    }

    [Fact]
    public async Task UnavailableStorage_ReturnsFailureInsteadOfEmptySuccess_AndCancellationPropagates()
    {
        await using var db = _fixture.CreateContext();
        var connection = new SqlConnectionStringBuilder(db.Database.GetConnectionString()) { InitialCatalog = $"SIMS_Missing_{Guid.NewGuid():N}" };
        db.Database.SetConnectionString(connection.ConnectionString);
        var result = await NotificationTestData.Service(db).GetInboxAsync(1, false, 1);
        Assert.Equal(NotificationResultCode.Unavailable, result.Code);
        Assert.Null(result.Data);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => NotificationTestData.Service(db).GetInboxAsync(1, false, 1, cancelled.Token));
    }

    [Fact]
    public async Task Publisher_WithStudentNotifier_WritesOnePersistentNotificationPerRecipient()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var eventId = Guid.NewGuid();
        await using var db = _fixture.CreateContext();
        var publisher = new AssignmentPublisher([new StudentNotifier(NotificationTestData.Sink(db))]);
        var created = new AssignmentCreatedEvent(eventId, data.AssignmentId, data.Class.ClassId, "Bài tập mới",
            new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero), data.Message().DueAt, data.Class.StudentIds);
        await publisher.PublishAsync(created);
        await publisher.PublishAsync(created);
        Assert.Equal(3, await db.StudentNotifications.CountAsync(item => item.EventId == eventId));
    }

    [Fact]
    public async Task DatabaseRejectsUnknownKindAndMissingAssignment_WithoutSinkValidation()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using var db = _fixture.CreateContext();
        StudentNotification Row(int assignmentId, AssignmentNotificationKind kind) => new()
        {
            EventId = Guid.NewGuid(),
            AssignmentId = assignmentId,
            ClassRoomId = data.Class.ClassId,
            StudentId = data.Class.StudentIds[0],
            Kind = kind,
            Title = "Constraint test",
            CreatedAt = DateTimeOffset.UtcNow,
            DueAt = data.Message().DueAt
        };
        db.StudentNotifications.Add(Row(data.AssignmentId, (AssignmentNotificationKind)999));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        db.ChangeTracker.Clear();
        db.StudentNotifications.Add(Row(int.MaxValue, AssignmentNotificationKind.AssignmentCreated));
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task SchemaUpgrade_IsIdempotentAndPreservesNotificationsReadStateAndExistingData()
    {
        var fixture = new AttendanceSqlServerFixture();
        await fixture.InitializeAsync();
        try
        {
            var data = await NotificationTestData.SeedAsync(fixture);
            await using var db = fixture.CreateContext();
            var usersBefore = await db.Users.CountAsync();
            await db.Database.ExecuteSqlRawAsync("DROP TABLE dbo.student_notifications;");
            var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "CreateStudentNotifications.sql"));
            await db.Database.ExecuteSqlRawAsync(script);
            var message = data.Message();
            await NotificationTestData.Sink(db).DeliverAsync(message);
            var id = (await db.StudentNotifications.SingleAsync()).NotificationId;
            await NotificationTestData.Service(db).MarkReadAsync(message.StudentId, id);
            db.ChangeTracker.Clear();
            var readAt = (await db.StudentNotifications.SingleAsync()).ReadAt;
            await db.Database.ExecuteSqlRawAsync(script);
            db.ChangeTracker.Clear();
            var item = Assert.Single(await db.StudentNotifications.ToListAsync());
            Assert.Equal(message.Title, item.Title);
            Assert.Equal(readAt, item.ReadAt);
            Assert.Equal(usersBefore, await db.Users.CountAsync());
            db.StudentNotifications.Add(new StudentNotification
            {
                EventId = message.EventId,
                Kind = message.Kind,
                StudentId = message.StudentId,
                AssignmentId = message.AssignmentId,
                ClassRoomId = message.ClassRoomId,
                Title = "Duplicate",
                CreatedAt = DateTimeOffset.UtcNow,
                DueAt = message.DueAt
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
        finally { await fixture.DisposeAsync(); }
    }
}
