using Microsoft.EntityFrameworkCore;
using SIMS.Models;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers;

namespace SIMS.Tests.Unit;

public sealed class SubjectServiceTests : IDisposable
{
    private readonly InMemoryTestDatabase _database = new();
    private readonly SimsDbContext _db;
    private readonly SubjectService _service;
    private readonly Major _it;
    private readonly Major _se;

    public SubjectServiceTests()
    {
        _db = _database.CreateContext();
        _service = new SubjectService(new SubjectRepository(_db));
        _it = new Major { Code = "IT", Name = "Công nghệ thông tin" };
        _se = new Major { Code = "SE", Name = "Kỹ thuật phần mềm" };
        _db.Majors.AddRange(_it, _se);
        _db.SaveChanges();
    }

    [Fact]
    public async Task Create_Valid_UppercasesCodeAndCreatesOneMajorSubjectLink()
    {
        var result = await _service.CreateAsync(NewSubject("  web301 ", _it.MajorId));

        Assert.Equal(SubjectResult.Success, result);
        var saved = await _db.Subjects.SingleAsync();
        Assert.Equal("WEB301", saved.Code);
        var link = await _db.MajorSubjects.SingleAsync();
        Assert.Equal((_it.MajorId, saved.SubjectId), (link.MajorId, link.SubjectId));
    }

    [Fact]
    public async Task Create_CreditsAboveSix_IsAllowed()
    {
        var subject = NewSubject("PRJ301", _it.MajorId);
        subject.Credits = 10;

        Assert.Equal(SubjectResult.Success, await _service.CreateAsync(subject));
        Assert.Equal(10, (await _db.Subjects.SingleAsync()).Credits);
    }

    [Fact]
    public async Task Create_WithPrerequisite_SavesItAsInformation()
    {
        var prf = await AddSubjectAsync("PRF192", _it.MajorId);
        var subject = NewSubject("PRO192", _it.MajorId);
        subject.PrerequisiteId = prf.SubjectId;

        Assert.Equal(SubjectResult.Success, await _service.CreateAsync(subject));
        Assert.Equal(prf.SubjectId, (await _db.Subjects.SingleAsync(s => s.Code == "PRO192")).PrerequisiteId);
    }

    [Fact]
    public async Task Create_PrerequisiteNotExisting_IsDroppedWithoutError()
    {
        var subject = NewSubject("PRO192", _it.MajorId);
        subject.PrerequisiteId = 999;

        Assert.Equal(SubjectResult.Success, await _service.CreateAsync(subject));
        Assert.Null((await _db.Subjects.SingleAsync()).PrerequisiteId);
    }

    [Fact]
    public async Task Update_CyclicPrerequisite_IsAllowed_NoConstraint()
    {
        var a = await AddSubjectAsync("A1", _it.MajorId);
        var b = await AddSubjectAsync("B1", _it.MajorId, a.SubjectId);

        var result = await _service.UpdateAsync(Edit(a, s => s.PrerequisiteId = b.SubjectId));

        Assert.Equal(SubjectResult.Success, result);
        Assert.Equal(b.SubjectId, (await _db.Subjects.AsNoTracking().SingleAsync(s => s.SubjectId == a.SubjectId)).PrerequisiteId);
    }

    [Fact]
    public async Task Update_PrerequisiteIsItself_IsDropped()
    {
        var a = await AddSubjectAsync("A1", _it.MajorId);

        Assert.Equal(SubjectResult.Success, await _service.UpdateAsync(Edit(a, s => s.PrerequisiteId = a.SubjectId)));
        Assert.Null((await _db.Subjects.AsNoTracking().SingleAsync()).PrerequisiteId);
    }

    [Fact]
    public async Task GetPrerequisiteOptions_ExcludesSubjectBeingEdited()
    {
        var a = await AddSubjectAsync("A1", _it.MajorId);
        var b = await AddSubjectAsync("B1", _it.MajorId);

        var options = await _service.GetPrerequisiteOptionsAsync(a.SubjectId);

        Assert.Equal(new[] { b.SubjectId }, options.Select(o => o.Id).ToArray());
    }

    [Fact]
    public async Task Create_DuplicateCodeIgnoringCase_ReturnsDuplicateCode()
    {
        await AddSubjectAsync("WEB301", _it.MajorId);

        Assert.Equal(SubjectResult.DuplicateCode, await _service.CreateAsync(NewSubject("web301", _it.MajorId)));
        Assert.Equal(1, await _db.Subjects.CountAsync());
    }

    [Fact]
    public async Task Create_UnknownMajor_ReturnsMajorNotFound()
    {
        Assert.Equal(SubjectResult.MajorNotFound, await _service.CreateAsync(NewSubject("X1", 999)));
        Assert.Empty(await _db.MajorSubjects.ToListAsync());
    }

    [Fact]
    public async Task Update_ChangeMajor_MovesMajorSubjectLink()
    {
        await _service.CreateAsync(NewSubject("WEB301", _it.MajorId));
        var subject = await _db.Subjects.AsNoTracking().SingleAsync();

        var result = await _service.UpdateAsync(Edit(subject, s => { s.MajorId = _se.MajorId; s.Credits = 8; }));

        Assert.Equal(SubjectResult.Success, result);
        var link = await _db.MajorSubjects.SingleAsync();
        Assert.Equal(_se.MajorId, link.MajorId);
        var saved = await _db.Subjects.SingleAsync();
        Assert.Equal((_se.MajorId, 8), (saved.MajorId, saved.Credits));
    }

    [Fact]
    public async Task Update_ToCodeOfAnotherSubject_ReturnsDuplicateCode()
    {
        await AddSubjectAsync("A1", _it.MajorId);
        var b = await AddSubjectAsync("B1", _it.MajorId);

        Assert.Equal(SubjectResult.DuplicateCode, await _service.UpdateAsync(Edit(b, s => s.Code = "a1")));
    }

    [Fact]
    public async Task Update_UnknownMajor_ReturnsMajorNotFound()
    {
        var subject = await AddSubjectAsync("A1", _it.MajorId);

        Assert.Equal(SubjectResult.MajorNotFound, await _service.UpdateAsync(Edit(subject, s => s.MajorId = 999)));
    }

    [Fact]
    public async Task Update_UnknownId_ReturnsNotFound()
    {
        var subject = NewSubject("X1", _it.MajorId);
        subject.SubjectId = 999;

        Assert.Equal(SubjectResult.NotFound, await _service.UpdateAsync(subject));
    }

    [Fact]
    public async Task Delete_UnusedSubject_RemovesSubjectAndLink()
    {
        await _service.CreateAsync(NewSubject("WEB301", _it.MajorId));
        var id = (await _db.Subjects.SingleAsync()).SubjectId;

        Assert.Equal(SubjectResult.Success, await _service.DeleteAsync(id));
        Assert.Empty(await _db.Subjects.ToListAsync());
        Assert.Empty(await _db.MajorSubjects.ToListAsync());
    }

    [Fact]
    public async Task Delete_SubjectUsedAsPrerequisite_ClearsReferenceAndDeletes()
    {
        // Tiên quyết chỉ là thông tin tham khảo nên không được chặn việc xóa.
        var a = await AddSubjectAsync("A1", _it.MajorId);
        var b = await AddSubjectAsync("B1", _it.MajorId, a.SubjectId);

        Assert.Equal(SubjectResult.Success, await _service.DeleteAsync(a.SubjectId));
        Assert.Null((await _db.Subjects.AsNoTracking().SingleAsync(s => s.SubjectId == b.SubjectId)).PrerequisiteId);
    }

    [Fact]
    public async Task Delete_SubjectWithClass_ReturnsInUse()
    {
        var subject = await AddSubjectAsync("WEB301", _it.MajorId);
        _db.ClassRooms.Add(new ClassRoom { Code = "CLS01", SubjectId = subject.SubjectId, Capacity = 30, Semester = "FA26" });
        await _db.SaveChangesAsync();

        Assert.Equal(SubjectResult.InUse, await _service.DeleteAsync(subject.SubjectId));
        Assert.Equal(1, await _db.Subjects.CountAsync());
    }

    [Fact]
    public async Task Delete_UnknownId_ReturnsNotFound()
    {
        Assert.Equal(SubjectResult.NotFound, await _service.DeleteAsync(999));
    }

    [Fact]
    public async Task GetAll_SortedByCode_WithMajorNameAndPrerequisiteCode()
    {
        var prf = await AddSubjectAsync("PRF192", _it.MajorId);
        await AddSubjectAsync("PRO192", _se.MajorId, prf.SubjectId);

        var list = await _service.GetAllAsync();

        Assert.Equal(new[] { "PRF192", "PRO192" }, list.Select(s => s.Code).ToArray());
        var pro = list.Single(s => s.Code == "PRO192");
        Assert.Equal("Kỹ thuật phần mềm", pro.MajorName);
        Assert.Equal("PRF192", pro.PrerequisiteCode);
        Assert.Null(list.Single(s => s.Code == "PRF192").PrerequisiteCode);
    }

    private static Subject NewSubject(string code, int majorId) =>
        new() { Code = code, Name = "Môn " + code, Credits = 3, MajorId = majorId };

    // Bản sao rời (giống dữ liệu form gửi lên), không dùng chung entity đang được theo dõi.
    private static Subject Edit(Subject source, Action<Subject> change)
    {
        var copy = new Subject
        {
            SubjectId = source.SubjectId,
            Code = source.Code,
            Name = source.Name,
            Credits = source.Credits,
            MajorId = source.MajorId,
            PrerequisiteId = source.PrerequisiteId,
            Description = source.Description
        };
        change(copy);
        return copy;
    }

    private async Task<Subject> AddSubjectAsync(string code, int majorId, int? prerequisiteId = null)
    {
        var subject = NewSubject(code, majorId);
        subject.PrerequisiteId = prerequisiteId;
        _db.Subjects.Add(subject);
        await _db.SaveChangesAsync();
        return subject;
    }

    public void Dispose()
    {
        _db.Dispose();
        _database.Dispose();
    }
}
