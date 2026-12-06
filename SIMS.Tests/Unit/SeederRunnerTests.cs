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
