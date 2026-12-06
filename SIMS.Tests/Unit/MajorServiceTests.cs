using Microsoft.EntityFrameworkCore;
using SIMS.Models;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers;

namespace SIMS.Tests.Unit;

public sealed class MajorServiceTests : IDisposable
{
    private readonly InMemoryTestDatabase _database = new();
    private readonly SimsDbContext _db;
    private readonly MajorService _service;

    public MajorServiceTests()
    {
        _db = _database.CreateContext();
        _service = new MajorService(new MajorRepository(_db));
    }

    [Fact]
    public async Task Create_Valid_TrimsAndUppercasesCode()
    {
        var result = await _service.CreateAsync(new Major { Code = "  it ", Name = " Công nghệ thông tin ", Description = "  " });

        Assert.Equal(MajorResult.Success, result);
        var saved = await _db.Majors.SingleAsync();
        Assert.Equal("IT", saved.Code);
        Assert.Equal("Công nghệ thông tin", saved.Name);
        Assert.Null(saved.Description);
    }

    [Fact]
    public async Task Create_DuplicateCodeIgnoringCase_ReturnsDuplicateCode()
    {
        await AddMajorAsync("SE");

        var result = await _service.CreateAsync(new Major { Code = "se", Name = "Khác" });

        Assert.Equal(MajorResult.DuplicateCode, result);
        Assert.Equal(1, await _db.Majors.CountAsync());
    }

    [Fact]
    public async Task Update_KeepOwnCode_Succeeds()
    {
        var major = await AddMajorAsync("SE");

        var result = await _service.UpdateAsync(new Major { MajorId = major.MajorId, Code = "se", Name = "Kỹ thuật phần mềm", Description = "Mới" });

        Assert.Equal(MajorResult.Success, result);
        var saved = await _db.Majors.SingleAsync();
        Assert.Equal("Kỹ thuật phần mềm", saved.Name);
        Assert.Equal("Mới", saved.Description);
    }

    [Fact]
    public async Task Update_ToCodeOfAnotherMajor_ReturnsDuplicateCode()
    {
        await AddMajorAsync("IT");
        var se = await AddMajorAsync("SE");

        var result = await _service.UpdateAsync(new Major { MajorId = se.MajorId, Code = "IT", Name = "SE" });

        Assert.Equal(MajorResult.DuplicateCode, result);
        Assert.Equal("SE", (await _db.Majors.FindAsync(se.MajorId))!.Code);
    }

    [Fact]
    public async Task Update_UnknownId_ReturnsNotFound()
    {
        Assert.Equal(MajorResult.NotFound, await _service.UpdateAsync(new Major { MajorId = 999, Code = "X", Name = "X" }));
    }

    [Fact]
    public async Task Delete_UnusedMajor_RemovesIt()
    {
        var major = await AddMajorAsync("WD");

        var result = await _service.DeleteAsync(major.MajorId);

        Assert.Equal(MajorResult.Success, result);
        Assert.Empty(await _db.Majors.ToListAsync());
    }

    [Fact]
    public async Task Delete_MajorWithSubject_ReturnsInUse()
    {
        var major = await AddMajorAsync("IT");
        _db.Subjects.Add(new Subject { Code = "WEB301", Name = "Web", Credits = 3, MajorId = major.MajorId });
        await _db.SaveChangesAsync();

        Assert.Equal(MajorResult.InUse, await _service.DeleteAsync(major.MajorId));
        Assert.Equal(1, await _db.Majors.CountAsync());
    }

    [Fact]
    public async Task Delete_MajorWithStudent_ReturnsInUse()
    {
        var major = await AddMajorAsync("IT");
        _db.Users.Add(new User { Email = "sv@test.invalid", FullName = "SV", Role = Roles.Student, MajorId = major.MajorId });
        await _db.SaveChangesAsync();

        Assert.Equal(MajorResult.InUse, await _service.DeleteAsync(major.MajorId));
    }

    [Fact]
    public async Task Delete_UnknownId_ReturnsNotFound()
    {
        Assert.Equal(MajorResult.NotFound, await _service.DeleteAsync(999));
    }

    [Fact]
    public async Task GetAll_CountsSubjectsAndOnlyStudents()
    {
        var major = await AddMajorAsync("IT");
        await AddMajorAsync("SE");
        _db.Subjects.AddRange(
            new Subject { Code = "A1", Name = "A1", Credits = 3, MajorId = major.MajorId },
            new Subject { Code = "A2", Name = "A2", Credits = 3, MajorId = major.MajorId });
        _db.Users.AddRange(
            new User { Email = "sv1@test.invalid", FullName = "SV1", Role = Roles.Student, MajorId = major.MajorId },
            new User { Email = "gv@test.invalid", FullName = "GV", Role = Roles.Teacher, MajorId = major.MajorId });
        await _db.SaveChangesAsync();

        var list = await _service.GetAllAsync();

        var it = list.Single(m => m.Code == "IT");
        Assert.Equal(2, it.SubjectCount);
        Assert.Equal(1, it.StudentCount);
        var se = list.Single(m => m.Code == "SE");
        Assert.Equal(0, se.SubjectCount);
        Assert.Equal(0, se.StudentCount);
    }

    private async Task<Major> AddMajorAsync(string code)
    {
        var major = new Major { Code = code, Name = code };
        _db.Majors.Add(major);
        await _db.SaveChangesAsync();
        return major;
    }

    public void Dispose()
    {
        _db.Dispose();
        _database.Dispose();
    }
}
