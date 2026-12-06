using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Fakes;

public sealed class AttendanceSqlServerFixture : IAsyncLifetime
{
    private readonly string _databaseName = $"SIMS_AttendanceTests_{Guid.NewGuid():N}";
    private readonly string _connectionString;

    public AttendanceSqlServerFixture()
    {
        var connection = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("SIMS_TEST_SQLSERVER")
            ?? @"Server=(localdb)\MSSQLLocalDB;Integrated Security=true;TrustServerCertificate=true")
        {
            InitialCatalog = _databaseName,
            MultipleActiveResultSets = false,
            ConnectTimeout = 15
        };
        _connectionString = connection.ConnectionString;
    }

    public SimsDbContext CreateContext() => new(new DbContextOptionsBuilder<SimsDbContext>()
        .UseSqlServer(_connectionString, options => options.CommandTimeout(15)).Options);

    public static AttendanceRepository Repository(SimsDbContext db)
        => new(db, NullLogger<AttendanceRepository>.Instance);

    public static AttendanceService Service(SimsDbContext db) => new(Repository(db));

    public async Task InitializeAsync()
    {
        await using var db = CreateContext();
        await db.Database.EnsureCreatedAsync();
    }

    public async Task DisposeAsync()
    {
        // Chỉ xóa database ngẫu nhiên do fixture này tạo, tuyệt đối không dùng database SIMS.
        if (!new SqlConnectionStringBuilder(_connectionString).InitialCatalog.Equals(_databaseName, StringComparison.Ordinal)
            || !_databaseName.StartsWith("SIMS_AttendanceTests_", StringComparison.Ordinal))
            throw new InvalidOperationException("Sai database kiểm thử.");
        await using var db = CreateContext();
        await db.Database.EnsureDeletedAsync();
    }

    public async Task<AttendanceSqlScenario> SeedAsync()
    {
        await using var db = CreateContext();
        var suffix = Guid.NewGuid().ToString("N");
        var teacher = new User { Email = $"teacher-{suffix}@test.invalid", FullName = "Teacher", Role = Roles.Teacher };
        var otherTeacher = new User { Email = $"other-{suffix}@test.invalid", FullName = "Other teacher", Role = Roles.Teacher };
        var students = Enumerable.Range(0, 3).Select(index => new User
        {
            Email = $"student-{index}-{suffix}@test.invalid",
            FullName = $"Student {index}",
            Role = Roles.Student,
            StudentCode = index == 0 ? null : $"{suffix}{index}"
        }).ToArray();
        var major = new Major { Code = suffix, Name = "Test major" };
        db.Users.AddRange(students.Append(teacher).Append(otherTeacher));
        db.Majors.Add(major);
        await db.SaveChangesAsync();
        var subject = new Subject { Code = suffix, Name = "Test subject", MajorId = major.MajorId, Credits = 3 };
        db.Subjects.Add(subject);
        await db.SaveChangesAsync();
        var room = new ClassRoom { Code = suffix, SubjectId = subject.SubjectId, TeacherId = teacher.UserId, Capacity = 30 };
        db.ClassRooms.Add(room);
        await db.SaveChangesAsync();
        var session = new ClassSession { ClassId = room.ClassId, Date = new DateTime(2026, 12, 5, 9, 30, 0), Topic = "Buoi hoc test" };
        db.ClassSessions.Add(session);
        db.Enrollments.AddRange(students.Select(student => new Enrollment { ClassId = room.ClassId, UserId = student.UserId }));
        await db.SaveChangesAsync();
        return new(teacher.UserId, otherTeacher.UserId, room.ClassId, session.SessionId, students.Select(student => student.UserId).ToArray());
    }
}
