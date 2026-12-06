using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes;

namespace SIMS.Tests.Integration;

[Trait("Category", "SqlServer")]
public sealed class AttendanceSchemaUpgradeTests
{
    [Fact]
    public async Task ExistingSchema_UpgradeIsIdempotent_PreservesMarks_AndEnforcesConstraints()
    {
        var fixture = new AttendanceSqlServerFixture();
        await fixture.InitializeAsync();
        try
        {
            var data = await fixture.SeedAsync();
            await using var db = fixture.CreateContext();
            await RemoveAttendanceConstraintsAsync(db);
            db.Attendances.Add(new Attendance { ClassSessionId = data.SessionId, UserId = data.StudentIds[0], Status = "A" });
            await db.SaveChangesAsync();
            var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "EnsureAttendanceConstraints.sql"));
            await db.Database.ExecuteSqlRawAsync(script);
            await db.Database.ExecuteSqlRawAsync(script);
            Assert.Equal("A", (await db.Attendances.SingleAsync()).Status);
            db.Attendances.Add(new Attendance { ClassSessionId = data.SessionId, UserId = data.StudentIds[0], Status = "P" });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
            db.ChangeTracker.Clear();
            db.Attendances.Add(new Attendance { ClassSessionId = data.SessionId, UserId = data.StudentIds[1], Status = "p" });
            await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }

    [Fact]
    public async Task ExistingSchema_WithDuplicates_UpgradeRefusesToDeleteOrRewriteData()
    {
        var fixture = new AttendanceSqlServerFixture();
        await fixture.InitializeAsync();
        try
        {
            var data = await fixture.SeedAsync();
            await using var db = fixture.CreateContext();
            await RemoveAttendanceConstraintsAsync(db);
            db.Attendances.AddRange(
                new Attendance { ClassSessionId = data.SessionId, UserId = data.StudentIds[0], Status = "A" },
                new Attendance { ClassSessionId = data.SessionId, UserId = data.StudentIds[0], Status = "L" });
            await db.SaveChangesAsync();
            var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "EnsureAttendanceConstraints.sql"));
            await Assert.ThrowsAnyAsync<DbException>(() => db.Database.ExecuteSqlRawAsync(script));
            Assert.Equal(2, await db.Attendances.CountAsync());
            Assert.Equal(new[] { "A", "L" }, await db.Attendances.OrderBy(mark => mark.AttendanceId).Select(mark => mark.Status).ToArrayAsync());
        }
        finally
        {
            await fixture.DisposeAsync();
        }
    }

    [Fact]
    public async Task ExistingSchema_AddNoteIsIdempotent_PreservesOldRowsAndNewNotes()
    {
        var fixture = new AttendanceSqlServerFixture();
        await fixture.InitializeAsync();
        try
        {
            var data = await fixture.SeedAsync();
            await using var db = fixture.CreateContext();
            db.Attendances.Add(new Attendance { ClassSessionId = data.SessionId, UserId = data.StudentIds[0], Status = "A" });
            await db.SaveChangesAsync();
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE dbo.attendances DROP COLUMN Note;");
            var script = await File.ReadAllTextAsync(Path.Combine(AppContext.BaseDirectory, "AddAttendanceNote.sql"));
            await db.Database.ExecuteSqlRawAsync(script);
            db.ChangeTracker.Clear();
            var mark = await db.Attendances.SingleAsync();
            Assert.Equal("A", mark.Status);
            Assert.Null(mark.Note);
            mark.Note = "Nghỉ có phép";
            await db.SaveChangesAsync();
            await db.Database.ExecuteSqlRawAsync(script);
            db.ChangeTracker.Clear();
            Assert.Equal("Nghỉ có phép", (await db.Attendances.SingleAsync()).Note);
        }
        finally { await fixture.DisposeAsync(); }
    }

    private static Task RemoveAttendanceConstraintsAsync(SIMS.SimsDB.SimsDbContext db)
        => db.Database.ExecuteSqlRawAsync("""
            ALTER TABLE dbo.attendances DROP CONSTRAINT CK_attendances_Status;
            DROP INDEX IX_attendances_ClassSessionId_UserId ON dbo.attendances;
            ALTER TABLE dbo.attendances ALTER COLUMN Status nvarchar(max) NOT NULL;
            """);
}
