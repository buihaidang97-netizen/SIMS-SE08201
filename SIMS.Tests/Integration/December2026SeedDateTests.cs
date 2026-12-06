using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB;
using SIMS.SimsDB.Seed;
using SIMS.Tests.Fakes;

namespace SIMS.Tests.Integration;

[Trait("Category", "SqlServer")]
public sealed class December2026SeedDateTests : IAsyncLifetime
{
    private readonly AttendanceSqlServerFixture _fixture = new();
    public Task InitializeAsync() => _fixture.InitializeAsync();
    public Task DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task FreshSeed_HasConsistentDecemberDates_AndDoesNotOverwriteExistingData()
    {
        await using var db = _fixture.CreateContext();
        DbSeeder.Seed(db);
        await AssertDecemberFlowAsync(db);
        var mark = await db.Attendances.FirstAsync();
        mark.Note = "Ghi chú của người dùng";
        await db.SaveChangesAsync();
        var before = await SnapshotExceptAuthorizedDateFieldsAsync(db);
        DbSeeder.Seed(db);
        Assert.Equal(before, await SnapshotExceptAuthorizedDateFieldsAsync(db));
        Assert.Equal(15, await db.Users.CountAsync());
    }

    [Fact]
    public async Task LegacyUpgrade_IsRepeatable_AndPreservesIdsMarksNotesScoresAndOtherFields()
    {
        await using var db = _fixture.CreateContext();
        DbSeeder.Seed(db);
        await MakeLegacyDatesAsync(db);
        db.ChangeTracker.Clear();
        var mark = await db.Attendances.FirstAsync();
        mark.Note = "Giữ nguyên ghi chú";
        await db.SaveChangesAsync();
        var before = await SnapshotExceptAuthorizedDateFieldsAsync(db);
        var script = await ScriptAsync();
        await db.Database.ExecuteSqlRawAsync(script);
        await AssertDecemberFlowAsync(db);
        Assert.Equal(before, await SnapshotExceptAuthorizedDateFieldsAsync(db));
        await db.Database.ExecuteSqlRawAsync(script);
        await AssertDecemberFlowAsync(db);
        Assert.Equal(before, await SnapshotExceptAuthorizedDateFieldsAsync(db));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AmbiguousOrManuallyEditedSamples_AreRejectedWithoutPartialDateUpdates(bool extraSession)
    {
        await using var db = _fixture.CreateContext();
        DbSeeder.Seed(db);
        await MakeLegacyDatesAsync(db);
        db.ChangeTracker.Clear();
        var session = await db.ClassSessions.OrderBy(item => item.SessionId).FirstAsync();
        if (extraSession) db.ClassSessions.Add(new() { ClassId = session.ClassId, Date = session.Date.AddDays(1) });
        else session.Date = session.Date.AddDays(1);
        await db.SaveChangesAsync();
        var before = await db.ClassSessions.AsNoTracking().OrderBy(item => item.SessionId).Select(item => item.Date).ToArrayAsync();
        var script = await ScriptAsync();
        // XACT_ABORT rolls the maintenance transaction back on its own explicit THROW guards.
        await Assert.ThrowsAsync<Microsoft.Data.SqlClient.SqlException>(() => db.Database.ExecuteSqlRawAsync(script));
        Assert.Equal(before, await db.ClassSessions.AsNoTracking().OrderBy(item => item.SessionId).Select(item => item.Date).ToArrayAsync());
        Assert.All(await db.Assignments.AsNoTracking().ToListAsync(), item => Assert.Equal(2025, item.Deadline.Year));
    }

    private static Task<string> ScriptAsync()
        => File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "MoveSeedDatesToDecember2026.sql"));

    private static Task MakeLegacyDatesAsync(SimsDbContext db) => db.Database.ExecuteSqlRawAsync("""
        UPDATE s SET Date=DATEADD(day,(CONVERT(int,RIGHT(c.Code,2))-1)*7,CONVERT(datetime2,'20250901',112))
        FROM dbo.class_sessions s JOIN dbo.classrooms c ON c.ClassId=s.ClassId;
        UPDATE e SET EnrolledAt=DATEADD(day,CONVERT(int,RIGHT(c.Code,2))-1,CONVERT(datetime2,'20250825',112))
        FROM dbo.enrollments e JOIN dbo.classrooms c ON c.ClassId=e.ClassId;
        UPDATE a SET Deadline=DATEADD(day,CONVERT(int,RIGHT(c.Code,2))-1,CONVERT(datetime2,'20250915',112))
        FROM dbo.assignments a JOIN dbo.classrooms c ON c.ClassId=a.ClassId;
        UPDATE sub SET SubmittedAt=DATEADD(day,CONVERT(int,RIGHT(c.Code,2))-1,CONVERT(datetime2,'20250916',112))
        FROM dbo.submissions sub JOIN dbo.assignments a ON a.AssignmentId=sub.AssignmentId JOIN dbo.classrooms c ON c.ClassId=a.ClassId;
        UPDATE dbo.classrooms SET Semester=CASE WHEN CONVERT(int,RIGHT(Code,2))%2=1 THEN N'2025.1' ELSE N'2025.2' END;
        """);

    private static async Task AssertDecemberFlowAsync(SimsDbContext db)
    {
        var sessions = await db.ClassSessions.AsNoTracking().ToListAsync();
        var enrollments = await db.Enrollments.AsNoTracking().ToListAsync();
        var assignments = await db.Assignments.AsNoTracking().ToListAsync();
        var submissions = await db.Submissions.AsNoTracking().ToListAsync();
        Assert.Equal(15, sessions.Count);
        Assert.Equal(15, enrollments.Count);
        Assert.Equal(15, assignments.Count);
        Assert.Equal(15, submissions.Count);
        var dates = sessions.Select(item => item.Date).Concat(enrollments.Select(item => item.EnrolledAt))
            .Concat(assignments.Select(item => item.Deadline)).Concat(submissions.Select(item => item.SubmittedAt));
        Assert.All(dates, date => { Assert.Equal(2026, date.Year); Assert.Equal(12, date.Month); });
        foreach (var session in sessions)
        {
            var enrollment = Assert.Single(enrollments, item => item.ClassId == session.ClassId);
            var assignment = Assert.Single(assignments, item => item.ClassId == session.ClassId);
            var submission = Assert.Single(submissions, item => item.AssignmentId == assignment.AssignmentId);
            Assert.Equal(enrollment.EnrolledAt.AddDays(1), session.Date);
            Assert.Equal(session.Date.AddDays(14), assignment.Deadline);
            Assert.Equal(assignment.Deadline.AddDays(1), submission.SubmittedAt);
        }
        Assert.All(await db.ClassRooms.AsNoTracking().ToListAsync(), item => Assert.StartsWith("2026.", item.Semester));
    }

    private static async Task<string> SnapshotExceptAuthorizedDateFieldsAsync(SimsDbContext db)
    {
        var snapshot = new
        {
            Users = await db.Users.AsNoTracking().OrderBy(item => item.UserId).ToListAsync(),
            Marks = await db.Attendances.AsNoTracking().OrderBy(item => item.AttendanceId).ToListAsync(),
            Classes = await db.ClassRooms.AsNoTracking().OrderBy(item => item.ClassId)
                .Select(item => new { item.ClassId, item.SubjectId, item.TeacherId, item.Code, item.Capacity }).ToListAsync(),
            Sessions = await db.ClassSessions.AsNoTracking().OrderBy(item => item.SessionId)
                .Select(item => new { item.SessionId, item.ClassId, item.Topic, item.SlotNumber, item.StartTime, item.EndTime, item.Room }).ToListAsync(),
            Enrollments = await db.Enrollments.AsNoTracking().OrderBy(item => item.EnrollmentId)
                .Select(item => new { item.EnrollmentId, item.UserId, item.ClassId, item.Status }).ToListAsync(),
            Assignments = await db.Assignments.AsNoTracking().OrderBy(item => item.AssignmentId)
                .Select(item => new { item.AssignmentId, item.ClassId, item.Title, item.Type, item.MaxScore }).ToListAsync(),
            Submissions = await db.Submissions.AsNoTracking().OrderBy(item => item.SubmissionId)
                .Select(item => new { item.SubmissionId, item.AssignmentId, item.UserId, item.Content, item.Score }).ToListAsync()
        };
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(snapshot))));
    }
}
