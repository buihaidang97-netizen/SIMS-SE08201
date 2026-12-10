using SIMS.Models;
using SIMS.Services;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Unit.Classes;

namespace SIMS.Tests.Unit.Subjects;

public sealed class SubjectServiceTests
{
    private readonly FakeSubjectRepository _repo = new();
    private readonly SubjectService _service;

    public SubjectServiceTests()
    {
        _service = new SubjectService(_repo, new FixedTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero)));
    }

    private static Subject NewSubject(string code = "WEB301", int majorId = 1, int credits = 3, int? prerequisiteId = null) =>
        new() { Code = code, Name = "Lập trình Web", Credits = credits, MajorId = majorId, PrerequisiteId = prerequisiteId };

    // ---- Đọc dữ liệu ----

    [Fact]
    public async Task GetAll_ReturnsListFromRepository()
    {
        _repo.ListResult = [new SubjectListItemDto(1, "WEB301", "Web", null, 3, "CNTT", null)];

        Assert.Same(_repo.ListResult, await _service.GetAllAsync());
    }

    [Fact]
    public async Task GetById_ExistingAndUnknown()
    {
        var web = _repo.Seed("WEB301");

        Assert.Same(web, await _service.GetByIdAsync(web.SubjectId));
        Assert.Null(await _service.GetByIdAsync(999));
    }

    [Fact]
    public async Task GetMajorOptions_ReturnsOptionsFromRepository()
    {
        _repo.MajorOptionsResult = [new SubjectOptionDto(1, "IT — CNTT")];

        Assert.Same(_repo.MajorOptionsResult, await _service.GetMajorOptionsAsync());
    }

    [Fact]
    public async Task GetPrerequisiteOptions_ExcludesSubjectBeingEdited()
    {
        var a = _repo.Seed("A1");
        var b = _repo.Seed("B1");

        var options = await _service.GetPrerequisiteOptionsAsync(a.SubjectId);

        Assert.Equal(a.SubjectId, _repo.LastOptionsExcludeId);
        Assert.Equal(new[] { b.SubjectId }, options.Select(o => o.Id));
    }

    [Fact]
    public async Task GetPrerequisiteOptions_ForNewSubject_ListsAll()
    {
        _repo.Seed("A1");
        _repo.Seed("B1");

        Assert.Equal(2, (await _service.GetPrerequisiteOptionsAsync()).Count);
    }

    // ---- CreateAsync ----

    [Fact]
    public async Task Create_Valid_NormalizesAndSaves()
    {
        var subject = NewSubject(code: "  web301 ");
        subject.Name = "  Lập trình Web ";
        subject.Description = "  ";

        var result = await _service.CreateAsync(subject);

        Assert.Equal(SubjectResult.Success, result);
        Assert.Equal(1, _repo.AddCalls);
        var saved = Assert.Single(_repo.Subjects);
        Assert.Equal(("WEB301", "Lập trình Web", (string?)null), (saved.Code, saved.Name, saved.Description));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(10)] // không còn giới hạn trên 6 tín chỉ
    public async Task Create_AnyPositiveCredits_IsAccepted(int credits)
    {
        Assert.Equal(SubjectResult.Success, await _service.CreateAsync(NewSubject(credits: credits)));
        Assert.Equal(credits, Assert.Single(_repo.Subjects).Credits);
    }

    [Fact]
    public async Task Create_DuplicateCodeIgnoringCase_ReturnsDuplicateCode_AndDoesNotSave()
    {
        _repo.Seed("WEB301");

        Assert.Equal(SubjectResult.DuplicateCode, await _service.CreateAsync(NewSubject("web301")));
        Assert.Equal(0, _repo.AddCalls);
    }

    [Fact]
    public async Task Create_UnknownMajor_ReturnsMajorNotFound_AndDoesNotSave()
    {
        Assert.Equal(SubjectResult.MajorNotFound, await _service.CreateAsync(NewSubject(majorId: 999)));
        Assert.Equal(0, _repo.AddCalls);
    }

    [Fact]
    public async Task Create_WithExistingPrerequisite_SavesItAsInformation()
    {
        var prf = _repo.Seed("PRF192");

        await _service.CreateAsync(NewSubject("PRO192", prerequisiteId: prf.SubjectId));

        Assert.Equal(prf.SubjectId, _repo.Subjects.Single(s => s.Code == "PRO192").PrerequisiteId);
    }

    [Fact]
    public async Task Create_PrerequisiteNotExisting_IsDroppedWithoutError()
    {
        Assert.Equal(SubjectResult.Success, await _service.CreateAsync(NewSubject(prerequisiteId: 999)));
        Assert.Null(Assert.Single(_repo.Subjects).PrerequisiteId);
    }

    // ---- UpdateAsync ----

    [Fact]
    public async Task Update_Valid_CopiesFieldsAndPassesPreviousMajor()
    {
        var web = _repo.Seed("WEB301", majorId: 1);
        var change = NewSubject(" web302 ", majorId: 2, credits: 8);
        change.SubjectId = web.SubjectId;

        var result = await _service.UpdateAsync(change);

        Assert.Equal(SubjectResult.Success, result);
        Assert.Equal(1, _repo.UpdateCalls);
        Assert.Equal(1, _repo.LastPreviousMajorId); // repository dùng để chuyển dòng majors_subjects
        Assert.Equal(("WEB302", 2, 8), (web.Code, web.MajorId, web.Credits));
    }

    [Fact]
    public async Task Update_KeepOwnCode_ExcludesItselfFromDuplicateCheck()
    {
        var web = _repo.Seed("WEB301");
        var change = NewSubject("web301");
        change.SubjectId = web.SubjectId;

        Assert.Equal(SubjectResult.Success, await _service.UpdateAsync(change));
        Assert.Equal(("WEB301", web.SubjectId), _repo.LastCodeCheck);
    }

    [Fact]
    public async Task Update_ToCodeOfAnotherSubject_ReturnsDuplicateCode_AndKeepsOldValues()
    {
        _repo.Seed("A1");
        var b = _repo.Seed("B1");
        var change = NewSubject("a1");
        change.SubjectId = b.SubjectId;

        Assert.Equal(SubjectResult.DuplicateCode, await _service.UpdateAsync(change));
        Assert.Equal(0, _repo.UpdateCalls);
        Assert.Equal("B1", b.Code);
    }

    [Fact]
    public async Task Update_UnknownMajor_ReturnsMajorNotFound()
    {
        var web = _repo.Seed("WEB301");
        var change = NewSubject(majorId: 999);
        change.SubjectId = web.SubjectId;

        Assert.Equal(SubjectResult.MajorNotFound, await _service.UpdateAsync(change));
        Assert.Equal(0, _repo.UpdateCalls);
    }

    [Fact]
    public async Task Update_UnknownId_ReturnsNotFound()
    {
        var change = NewSubject();
        change.SubjectId = 999;

        Assert.Equal(SubjectResult.NotFound, await _service.UpdateAsync(change));
    }

    [Fact]
    public async Task Update_PrerequisiteIsItself_IsDropped()
    {
        var web = _repo.Seed("WEB301");
        var change = NewSubject(prerequisiteId: web.SubjectId);
        change.SubjectId = web.SubjectId;

        Assert.Equal(SubjectResult.Success, await _service.UpdateAsync(change));
        Assert.Null(web.PrerequisiteId);
    }

    [Fact]
    public async Task Update_CyclicPrerequisite_IsAllowed_NoConstraint()
    {
        var a = _repo.Seed("A1");
        var b = _repo.Seed("B1", prerequisiteId: a.SubjectId);
        var change = NewSubject("A1", prerequisiteId: b.SubjectId);
        change.SubjectId = a.SubjectId;

        Assert.Equal(SubjectResult.Success, await _service.UpdateAsync(change));
        Assert.Equal(b.SubjectId, a.PrerequisiteId);
    }

    // ---- DeleteAsync ----

    [Fact]
    public async Task Delete_UnusedSubject_Deletes()
    {
        var web = _repo.Seed("WEB301");

        Assert.Equal(SubjectResult.Success, await _service.DeleteAsync(web.SubjectId));
        Assert.Equal(1, _repo.DeleteCalls);
    }

    [Fact]
    public async Task Delete_SubjectUsedAsPrerequisiteOnly_IsNotBlocked()
    {
        var prf = _repo.Seed("PRF192");
        _repo.Seed("PRO192", prerequisiteId: prf.SubjectId);

        Assert.Equal(SubjectResult.Success, await _service.DeleteAsync(prf.SubjectId));
    }

    [Fact]
    public async Task Delete_SubjectInUse_ReturnsInUse_AndDoesNotDelete()
    {
        var web = _repo.Seed("WEB301");
        _repo.InUseIds.Add(web.SubjectId);

        Assert.Equal(SubjectResult.InUse, await _service.DeleteAsync(web.SubjectId));
        Assert.Equal(0, _repo.DeleteCalls);
    }

    [Fact]
    public async Task Delete_UnknownId_ReturnsNotFound()
    {
        Assert.Equal(SubjectResult.NotFound, await _service.DeleteAsync(999));
        Assert.Equal(0, _repo.DeleteCalls);
    }
}
