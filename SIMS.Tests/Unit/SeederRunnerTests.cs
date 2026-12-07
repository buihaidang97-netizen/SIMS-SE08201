using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;
using SIMS.SimsDB.Seed;
using SIMS.SimsDB.Seed.Members;
using SIMS.Tests.Helpers;

namespace SIMS.Tests.Unit;

public sealed class SeederRunnerTests : IDisposable
{
    private readonly InMemoryTestDatabase _database = new();
    private readonly SimsDbContext _db;

    public SeederRunnerTests()
    {
        _db = _database.CreateContext();
    }

    [Fact]
    public void Discover_FindsMemberSeedersInWebProject()
    {
        Assert.Contains(SeederRunner.Discover(), s => s is HieuSeeder);
    }

    [Fact]
    public void Discover_SortsByOrderThenName_AndSkipsTypesWithoutEmptyConstructor()
    {
        var seeders = SeederRunner.Discover(typeof(SeederRunnerTests).Assembly);

        Assert.Equal(
            new[] { typeof(TestSeederA), typeof(TestSeederB), typeof(TestSeederLate) },
            seeders.Select(s => s.GetType()).ToArray());
    }

    [Fact]
    public void RunAll_FailingSeeder_DiscardsItsChangesAndContinues()
    {
        var seeders = new ISeeder[] { new FailingSeeder("Seeder lỗi giả lập"), new TestSeederA() };

        SeederRunner.RunAll(_db, NullLogger.Instance, seeders);

        var codes = _db.Majors.Select(m => m.Code).ToList();
        Assert.Equal(new[] { "T-A" }, codes);
    }

    [Fact]
    public void HieuSeeder_RunTwice_DoesNotDuplicate_AndKeepsPrerequisiteChain()
    {
        var seeder = new HieuSeeder();

        seeder.Seed(_db);
        var majors = _db.Majors.Count();
        var subjects = _db.Subjects.Count();
        seeder.Seed(_db);

        Assert.Equal(majors, _db.Majors.Count());
        Assert.Equal(subjects, _db.Subjects.Count());
        Assert.Equal(subjects, _db.MajorSubjects.Count());

        var prf = _db.Subjects.Single(s => s.Code == "H-PRF192");
        var pro = _db.Subjects.Single(s => s.Code == "H-PRO192");
        var csd = _db.Subjects.Single(s => s.Code == "H-CSD201");
        Assert.Null(prf.PrerequisiteId);
        Assert.Equal(prf.SubjectId, pro.PrerequisiteId);
        Assert.Equal(pro.SubjectId, csd.PrerequisiteId);
        Assert.True(_db.MajorSubjects.Any(ms => ms.SubjectId == csd.SubjectId && ms.MajorId == csd.MajorId));
    }

    [Fact]
    public void HieuSeeder_KeepsExistingRecordWithSameCode()
    {
        _db.Majors.Add(new Major { Code = "H-SE", Name = "Đã sửa tay" });
        _db.SaveChanges();

        new HieuSeeder().Seed(_db);

        Assert.Equal("Đã sửa tay", _db.Majors.Single(m => m.Code == "H-SE").Name);
    }

    private void SeedTeacherRoomAndSlots()
    {
        _db.Users.Add(new User { Email = "gv@test.invalid", FullName = "GV", Role = Roles.Teacher, Status = UserStatuses.Active });
        _db.Rooms.Add(new Room { Name = "P305", Capacity = 60 });
        _db.Slots.AddRange(Enumerable.Range(1, 6).Select(i =>
            new Slot { SlotNumber = i, StartTime = new TimeOnly(6 + 2 * i, 0), EndTime = new TimeOnly(7 + 2 * i, 0), Label = $"Ca {i}" }));
        _db.SaveChanges();
    }

    [Fact]
    public void HieuSeeder_DemoClass_Has15SessionsWithBothScheduleColumns_AndIsNotDuplicated()
    {
        SeedTeacherRoomAndSlots();
        var seeder = new HieuSeeder();

        seeder.Seed(_db);
        seeder.Seed(_db);

        var demo = _db.ClassRooms.Single(c => c.Code == "H-CLS01");
        var sessions = _db.ClassSessions.Where(s => s.ClassId == demo.ClassId).OrderBy(s => s.Date).ToList();
        Assert.Equal(15, sessions.Count);
        Assert.Equal((new DateTime(2027, 1, 4), 15), (demo.StartDate!.Value, demo.TotalSessions));
        Assert.All(sessions, s =>
        {
            Assert.Equal(6, s.SlotNumber);
            Assert.NotNull(s.SlotId);
            Assert.NotNull(s.RoomId);
            Assert.Equal("P305", s.Room);
            Assert.Contains(s.Date.DayOfWeek, new[] { DayOfWeek.Monday, DayOfWeek.Thursday });
        });
    }

    [Fact]
    public void HieuSeeder_WithoutTeacher_SkipsDemoClassWithoutError()
    {
        new HieuSeeder().Seed(_db);

        Assert.False(_db.ClassRooms.Any(c => c.Code == "H-CLS01"));
    }

    [Fact]
    public void HieuSeeder_DemoStudents_CoverEnrollmentCases_AndAreNotDuplicated()
    {
        var seeder = new HieuSeeder();

        seeder.Seed(_db);
        seeder.Seed(_db);

        var students = _db.Users.Where(u => u.StudentCode!.StartsWith("HS")).ToList();
        var se = _db.Majors.Single(m => m.Code == "H-SE").MajorId;
        Assert.Equal(8, students.Count);
        Assert.All(students, s => Assert.Equal(Roles.Student, s.Role));
        Assert.Equal(5, students.Count(s => s.MajorId == se && s.Status == UserStatuses.Active));
        Assert.Single(students, s => s.Status == UserStatuses.Inactive);
        Assert.Equal(2, students.Count(s => s.MajorId != se));
    }

    public void Dispose()
    {
        _db.Dispose();
        _database.Dispose();
    }
}

// Seeder giả chỉ dùng trong test; Discover(test assembly) phải tìm thấy và sắp đúng thứ tự.
public sealed class TestSeederB : ISeeder
{
    public int Order => 10;
    public void Seed(SimsDbContext db) { }
}

public sealed class TestSeederA : ISeeder
{
    public int Order => 10;
    public void Seed(SimsDbContext db)
    {
        if (!db.Majors.Any(m => m.Code == "T-A"))
        {
            db.Majors.Add(new Major { Code = "T-A", Name = "Test A" });
            db.SaveChanges();
        }
    }
}

public sealed class TestSeederLate : ISeeder
{
    public int Order => 99;
    public void Seed(SimsDbContext db) { }
}

public sealed class TestSeederNeedsArgument(string value) : ISeeder
{
    public int Order => 1;
    public void Seed(SimsDbContext db) => _ = value;
}

// Có tham số constructor nên Discover bỏ qua; chỉ truyền tay vào RunAll.
public sealed class FailingSeeder(string reason) : ISeeder
{
    public int Order => 1;
    public void Seed(SimsDbContext db)
    {
        db.Majors.Add(new Major { Code = "T-FAIL", Name = "Không được lưu" });
        throw new InvalidOperationException(reason);
    }
}
