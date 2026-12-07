using SIMS.SimsDB;
using SIMS.SimsDB.Entities;
using SIMS.SimsDB.Seed.Members;
using SIMS.Tests.Helpers;

namespace SIMS.Tests.Unit.Coursework;

public sealed class ThangSeederTests : IDisposable
{
    private readonly InMemoryTestDatabase _database = new();
    private readonly SimsDbContext _db;

    public ThangSeederTests()
    {
        _db = _database.CreateContext();
    }

    [Fact]
    public void Seed_WithoutBaseClass_DoesNothing()
    {
        new ThangSeeder().Seed(_db);

        Assert.Empty(_db.Assignments);
    }

    [Fact]
    public void Seed_RunTwice_DoesNotDuplicate_AndGradesDemoQuizWithQuizGrader()
    {
        _db.Subjects.Add(new Subject { SubjectId = 1, Code = "PRO192", Name = "OOP", Credits = 3 });
        _db.ClassRooms.Add(new ClassRoom { ClassId = 1, Code = "CLS01", SubjectId = 1 });
        _db.Users.Add(new User { UserId = 5, Email = "an@sims.edu", FullName = "An", Role = Roles.Student });
        _db.SaveChanges();

        new ThangSeeder().Seed(_db);
        var counts = (_db.Assignments.Count(), _db.Questions.Count(), _db.Submissions.Count(), _db.SubmissionDetails.Count());
        new ThangSeeder().Seed(_db);

        Assert.Equal((3, 8, 1, 4), counts);
        Assert.Equal(counts, (_db.Assignments.Count(), _db.Questions.Count(), _db.Submissions.Count(), _db.SubmissionDetails.Count()));
        Assert.All(_db.Assignments, a => Assert.StartsWith("T-", a.Title));
        Assert.Equal(7.5, _db.Submissions.Single().Score);
    }

    public void Dispose()
    {
        _db.Dispose();
        _database.Dispose();
    }
}
