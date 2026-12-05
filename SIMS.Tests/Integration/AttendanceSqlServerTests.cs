using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SIMS.Exceptions;
using SIMS.Models;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes;

namespace SIMS.Tests.Integration;

[Trait("Category", "SqlServer")]
public sealed class AttendanceSqlServerTests : IClassFixture<AttendanceSqlServerFixture>
{
    private readonly AttendanceSqlServerFixture _fixture;

    public AttendanceSqlServerTests(AttendanceSqlServerFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Read_MapsClassesSessionsAndRoster_WithoutInventingMarks()
    {
        var data = await _fixture.SeedAsync();
        await using var db = _fixture.CreateContext();
        var service = AttendanceSqlServerFixture.Service(db);
        var classes = await service.GetClassesAsync(data.TeacherId);
        var sessions = await service.GetSessionsAsync(data.TeacherId, data.ClassId);
        var sheet = await service.GetSheetAsync(data.TeacherId, data.ClassId, data.SessionId);

        Assert.True(classes.Succeeded);
        Assert.Equal("Test subject", Assert.Single(classes.Data!).SubjectName);
        Assert.Equal(new DateOnly(2026, 12, 5), Assert.Single(sessions.Data!).SessionDate);
        Assert.True(sheet.Succeeded);
        Assert.Equal(3, sheet.Data!.Students.Count);
        Assert.Null(sheet.Data.Students.Single(student => student.StudentId == data.StudentIds[0]).StudentCode);
        Assert.All(sheet.Data.Students, student => Assert.Null(student.Status));
    }

    [Fact]
    public async Task Save_InsertThenUpdate_PersistsAcrossContexts_WithoutDuplicates()
    {
        var data = await _fixture.SeedAsync();
        await using (var first = _fixture.CreateContext())
            Assert.True((await AttendanceSqlServerFixture.Service(first).SaveAsync(data.TeacherId, data.Request())).Succeeded);
        await using (var second = _fixture.CreateContext())
            Assert.True((await AttendanceSqlServerFixture.Service(second).SaveAsync(data.TeacherId, data.Request("L"))).Succeeded);
        await using var read = _fixture.CreateContext();
        var marks = await read.Attendances.Where(mark => mark.ClassSessionId == data.SessionId).ToListAsync();
        Assert.Equal(3, marks.Count);
        Assert.All(marks, mark => Assert.Equal("L", mark.Status));
    }

    [Fact]
    public async Task Roster_ExcludesInactiveAndNonStudent_PreservesOldAttendance()
    {
        var data = await _fixture.SeedAsync();
        await using (var setup = _fixture.CreateContext())
        {
            (await setup.Enrollments.SingleAsync(row => row.ClassId == data.ClassId && row.UserId == data.StudentIds[1])).Status = "Withdrawn";
            (await setup.Users.FindAsync(data.StudentIds[2]))!.Role = Roles.Admin;
            setup.Attendances.Add(new Attendance { ClassSessionId = data.SessionId, UserId = data.StudentIds[1], Status = "A" });
            await setup.SaveChangesAsync();
        }
        await using (var db = _fixture.CreateContext())
        {
            var service = AttendanceSqlServerFixture.Service(db);
            var sheet = await service.GetSheetAsync(data.TeacherId, data.ClassId, data.SessionId);
            Assert.Equal(data.StudentIds[0], Assert.Single(sheet.Data!.Students).StudentId);
            var request = new SaveAttendanceRequest(data.ClassId, data.SessionId, [new(data.StudentIds[0], "P")]);
            Assert.True((await service.SaveAsync(data.TeacherId, request)).Succeeded);
        }
        await using var read = _fixture.CreateContext();
        Assert.Equal("A", (await read.Attendances.SingleAsync(mark => mark.ClassSessionId == data.SessionId && mark.UserId == data.StudentIds[1])).Status);
    }

    [Theory]
    [InlineData("active")]
    [InlineData("Active ")]
    [InlineData("Cancelled")]
    public async Task Roster_RequiresExactActiveStatus(string status)
    {
        var data = await _fixture.SeedAsync();
        await using var db = _fixture.CreateContext();
        (await db.Enrollments.SingleAsync(row => row.ClassId == data.ClassId && row.UserId == data.StudentIds[0])).Status = status;
        await db.SaveChangesAsync();
        var sheet = await AttendanceSqlServerFixture.Service(db).GetSheetAsync(data.TeacherId, data.ClassId, data.SessionId);
        Assert.DoesNotContain(sheet.Data!.Students, row => row.StudentId == data.StudentIds[0]);
    }

    [Fact]
    public async Task Save_RejectsOtherTeacherStudentAndChangedRoster_WithoutWrites()
    {
        var data = await _fixture.SeedAsync();
        await using var db = _fixture.CreateContext();
        var service = AttendanceSqlServerFixture.Service(db);
        Assert.Equal(AttendanceResultCode.Forbidden, (await service.SaveAsync(data.OtherTeacherId, data.Request())).Code);
        Assert.Equal(AttendanceResultCode.Forbidden, (await service.SaveAsync(data.StudentIds[0], data.Request())).Code);
        (await db.Enrollments.SingleAsync(row => row.ClassId == data.ClassId && row.UserId == data.StudentIds[0])).Status = "Withdrawn";
        await db.SaveChangesAsync();
        Assert.Equal(AttendanceResultCode.RosterChanged, (await service.SaveAsync(data.TeacherId, data.Request())).Code);
        Assert.Empty(await db.Attendances.Where(mark => mark.ClassSessionId == data.SessionId).ToListAsync());
    }

    [Fact]
    public async Task Read_UnassignedClass_IsForbidden_AndOmittedFromTeacherList()
    {
        var data = await _fixture.SeedAsync();
        await using var db = _fixture.CreateContext();
        (await db.ClassRooms.FindAsync(data.ClassId))!.TeacherId = null;
        await db.SaveChangesAsync();
        var service = AttendanceSqlServerFixture.Service(db);
        Assert.Empty((await service.GetClassesAsync(data.TeacherId)).Data!);
        Assert.Equal(AttendanceResultCode.Forbidden, (await service.GetSheetAsync(data.TeacherId, data.ClassId, data.SessionId)).Code);
    }

    [Fact]
    public async Task Transaction_DisposeWithoutCommit_RollsBackInsertAndUpdate()
    {
        var data = await _fixture.SeedAsync();
        await using var db = _fixture.CreateContext();
        db.Attendances.Add(new Attendance { ClassSessionId = data.SessionId, UserId = data.StudentIds[0], Status = "A", Note = "Ghi chú cũ" });
        await db.SaveChangesAsync();
        var repository = AttendanceSqlServerFixture.Repository(db);
        await using (var transaction = await repository.BeginTransactionAsync())
        {
            Assert.Equal(IsolationLevel.Serializable, db.Database.CurrentTransaction!.GetDbTransaction().IsolationLevel);
            await repository.UpsertAsync(data.SessionId, data.StudentIds.Select(id => new AttendanceMarkDto(id, "L", "Ghi chú mới")).ToArray());
        }
        await using var read = _fixture.CreateContext();
        var mark = Assert.Single(await read.Attendances.Where(row => row.ClassSessionId == data.SessionId).ToListAsync());
        Assert.Equal("A", mark.Status);
        Assert.Equal("Ghi chú cũ", mark.Note);
        Assert.Empty(db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Transaction_ForeignKeyFailure_RollsBackEarlierWrites_AndMapsConflict()
    {
        var data = await _fixture.SeedAsync();
        await using var db = _fixture.CreateContext();
        var repository = AttendanceSqlServerFixture.Repository(db);
        await using (var transaction = await repository.BeginTransactionAsync())
        {
            await repository.UpsertAsync(data.SessionId, [new(data.StudentIds[0], "P")]);
            var error = await Assert.ThrowsAsync<AttendanceRepositoryException>(() => repository.UpsertAsync(data.SessionId, [new(int.MaxValue, "A")]));
            Assert.True(error.IsConflict);
        }
        await using var read = _fixture.CreateContext();
        Assert.Empty(await read.Attendances.Where(mark => mark.ClassSessionId == data.SessionId).ToListAsync());
    }

    [Fact]
    public async Task Transaction_RejectsNestedTransactionsAndWriteOutsideTransaction()
    {
        await using var db = _fixture.CreateContext();
        var repository = AttendanceSqlServerFixture.Repository(db);
        await Assert.ThrowsAsync<InvalidOperationException>(() => repository.UpsertAsync(1, []));
        await using var transaction = await repository.BeginTransactionAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => repository.BeginTransactionAsync());
    }

    [Theory]
    [InlineData("p")]
    [InlineData("X")]
    [InlineData("")]
    public async Task Database_RejectsInvalidStatus_EvenWithoutService(string status)
    {
        var data = await _fixture.SeedAsync();
        await using var db = _fixture.CreateContext();
        db.Attendances.Add(new Attendance { ClassSessionId = data.SessionId, UserId = data.StudentIds[0], Status = status });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Database_RejectsDuplicateSessionAndStudent()
    {
        var data = await _fixture.SeedAsync();
        await using var db = _fixture.CreateContext();
        db.Attendances.AddRange(
            new Attendance { ClassSessionId = data.SessionId, UserId = data.StudentIds[0], Status = "P" },
            new Attendance { ClassSessionId = data.SessionId, UserId = data.StudentIds[0], Status = "A" });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        await using var read = _fixture.CreateContext();
        Assert.Empty(await read.Attendances.Where(mark => mark.ClassSessionId == data.SessionId).ToListAsync());
    }

    [Fact]
    public async Task Save_ConcurrentRequests_ProduceOneCompleteSheetAndNoDuplicates()
    {
        var data = await _fixture.SeedAsync();
        async Task<AttendanceResult<int>> SaveAsync(string status)
        {
            await using var db = _fixture.CreateContext();
            return await AttendanceSqlServerFixture.Service(db).SaveAsync(data.TeacherId, data.Request(status));
        }
        var results = await Task.WhenAll(SaveAsync("P"), SaveAsync("L"));
        Assert.Contains(results, result => result.Succeeded);
        Assert.All(results, result => Assert.True(result.Succeeded || result.Code == AttendanceResultCode.DataConflict));
        await using var read = _fixture.CreateContext();
        var marks = await read.Attendances.Where(mark => mark.ClassSessionId == data.SessionId).ToListAsync();
        Assert.Equal(3, marks.Count);
        Assert.Single(marks.Select(mark => mark.Status).Distinct());
    }

    [Fact]
    public async Task Note_InsertUpdateAndClear_PersistsUnicodeAcrossContexts()
    {
        var data = await _fixture.SeedAsync();
        var note = "Đến muộn 10 phút\nCó thông báo trước.";
        async Task SaveAsync(string? text)
        {
            await using var db = _fixture.CreateContext();
            var request = new SaveAttendanceRequest(data.ClassId, data.SessionId,
                data.StudentIds.Select(id => new SaveAttendanceStudentRequest(id, "L", id == data.StudentIds[0] ? text : null)).ToArray());
            Assert.True((await AttendanceSqlServerFixture.Service(db).SaveAsync(data.TeacherId, request)).Succeeded);
        }
        async Task AssertNoteAsync(string? expected)
        {
            await using var read = _fixture.CreateContext();
            var sheet = await AttendanceSqlServerFixture.Service(read).GetSheetAsync(data.TeacherId, data.ClassId, data.SessionId);
            Assert.Equal(expected, sheet.Data!.Students.Single(row => row.StudentId == data.StudentIds[0]).Note);
            var stored = await read.Attendances.SingleAsync(row => row.ClassSessionId == data.SessionId && row.UserId == data.StudentIds[0]);
            Assert.Equal(expected, stored.Note);
        }
        await SaveAsync(note);
        await AssertNoteAsync(note);
        await SaveAsync(new string('á', 500));
        await AssertNoteAsync(new string('á', 500));
        await SaveAsync("");
        await AssertNoteAsync(null);
    }

    [Fact]
    public async Task SessionCards_CountOnlySavedMarksOfThatSession()
    {
        var data = await _fixture.SeedAsync();
        await using var db = _fixture.CreateContext();
        Assert.True((await AttendanceSqlServerFixture.Service(db).SaveAsync(data.TeacherId,
            new SaveAttendanceRequest(data.ClassId, data.SessionId,
                [new(data.StudentIds[0], "P"), new(data.StudentIds[1], "A"), new(data.StudentIds[2], "L")]))).Succeeded);
        var anotherSession = new ClassSession { ClassId = data.ClassId, Date = new DateTime(2026, 12, 6) };
        db.ClassSessions.Add(anotherSession);
        await db.SaveChangesAsync();
        db.Attendances.Add(new Attendance { ClassSessionId = anotherSession.SessionId, UserId = data.StudentIds[0], Status = "P" });
        await db.SaveChangesAsync();

        var sessions = (await AttendanceSqlServerFixture.Service(db).GetSessionsAsync(data.TeacherId, data.ClassId)).Data!;
        var first = sessions.Single(session => session.ClassSessionId == data.SessionId);
        var second = sessions.Single(session => session.ClassSessionId == anotherSession.SessionId);
        Assert.Equal((1, 1, 1), (first.PresentCount, first.AbsentCount, first.LateCount));
        Assert.Equal((1, 0, 0), (second.PresentCount, second.AbsentCount, second.LateCount));
    }

    [Fact]
    public async Task Database_RejectsNoteOver500Characters_WithoutService()
    {
        var data = await _fixture.SeedAsync();
        await using var db = _fixture.CreateContext();
        db.Attendances.Add(new Attendance { ClassSessionId = data.SessionId, UserId = data.StudentIds[0], Status = "P", Note = new string('x', 501) });
        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Cancellation_PropagatesAndRollsBackUncommittedWrites()
    {
        var data = await _fixture.SeedAsync();
        await using var db = _fixture.CreateContext();
        var repository = AttendanceSqlServerFixture.Repository(db);
        using var cancellation = new CancellationTokenSource();
        await using (var transaction = await repository.BeginTransactionAsync())
        {
            await repository.UpsertAsync(data.SessionId, [new(data.StudentIds[0], "P")]);
            cancellation.Cancel();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => transaction.CommitAsync(cancellation.Token));
        }
        await using var read = _fixture.CreateContext();
        Assert.Empty(await read.Attendances.Where(mark => mark.ClassSessionId == data.SessionId).ToListAsync());
    }
}
