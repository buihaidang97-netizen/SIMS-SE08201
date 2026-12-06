using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Fakes;

internal static class NotificationTestData
{
    public static StudentNotificationRepository Repository(SimsDbContext db) => new(db, NullLogger<StudentNotificationRepository>.Instance);
    public static StudentNotificationService Service(SimsDbContext db, TimeProvider? clock = null) => new(Repository(db), clock ?? TimeProvider.System);
    public static SqlAssignmentNotificationSink Sink(SimsDbContext db, TimeProvider? clock = null) => new(Repository(db), clock ?? TimeProvider.System);

    public static async Task<NotificationScenario> SeedAsync(AttendanceSqlServerFixture fixture)
    {
        var data = await fixture.SeedAsync();
        await using var db = fixture.CreateContext();
        var students = await db.Users.Where(user => data.StudentIds.Contains(user.UserId)).OrderBy(user => user.UserId).ToListAsync();
        var password = BCrypt.Net.BCrypt.HashPassword("test-password-123");
        foreach (var student in students) student.HashPassword = password;
        var assignment = new Assignment { ClassId = data.ClassId, Title = "Bài tập phân tích yêu cầu", Deadline = new DateTime(2026, 12, 20) };
        db.Assignments.Add(assignment);
        await db.SaveChangesAsync();
        return new(data, assignment.AssignmentId, students.Single(user => user.UserId == data.StudentIds[0]).Email,
            students.Single(user => user.UserId == data.StudentIds[1]).Email);
    }
}
