using SIMS.Models;
using SIMS.Services;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Unit.Majors;

public sealed class MajorServiceTests
{
    private readonly FakeMajorRepository _repo = new();
    private readonly MajorService _service;

    public MajorServiceTests()
    {
        _service = new MajorService(_repo);
    }

    // ---- GetAllAsync ----

    [Fact]
    public async Task GetAll_ReturnsListFromRepository()
    {
        _repo.ListResult = [new MajorListItemDto(1, "IT", "CNTT", null, 3, 10)];

        var list = await _service.GetAllAsync();

        Assert.Same(_repo.ListResult, list);
    }

    [Fact]
    public async Task GetAll_NoMajors_ReturnsEmptyList()
    {
        Assert.Empty(await _service.GetAllAsync());
    }

    // ---- GetByIdAsync ----

    [Fact]
    public async Task GetById_Existing_ReturnsMajor()
    {
        var it = _repo.Seed("IT");

        Assert.Same(it, await _service.GetByIdAsync(it.MajorId));
    }

    [Fact]
    public async Task GetById_Unknown_ReturnsNull()
    {
        Assert.Null(await _service.GetByIdAsync(999));
    }

    // ---- CreateAsync ----

    [Fact]
    public async Task Create_Valid_TrimsUppercasesAndSaves()
    {
        var result = await _service.CreateAsync(new Major { Code = "  it ", Name = "  Công nghệ thông tin ", Description = " Mô tả " });

        Assert.Equal(MajorResult.Success, result);
        Assert.Equal(1, _repo.AddCalls);
        var saved = Assert.Single(_repo.Majors);
        Assert.Equal(("IT", "Công nghệ thông tin", "Mô tả"), (saved.Code, saved.Name, saved.Description));
    }

    [Fact]
    public async Task Create_BlankDescription_StoredAsNull()
    {
        await _service.CreateAsync(new Major { Code = "SE", Name = "KTPM", Description = "   " });

        Assert.Null(Assert.Single(_repo.Majors).Description);
    }

    [Fact]
    public async Task Create_DuplicateCodeIgnoringCase_ReturnsDuplicateCode_AndDoesNotSave()
    {
        _repo.Seed("SE");

        var result = await _service.CreateAsync(new Major { Code = "se", Name = "Khác" });

        Assert.Equal(MajorResult.DuplicateCode, result);
        Assert.Equal(0, _repo.AddCalls);
    }

    [Fact]
    public async Task Create_IgnoresIncomingId_ChecksCodeAgainstAllMajors()
    {
        await _service.CreateAsync(new Major { MajorId = 42, Code = "WD", Name = "Web" });

        Assert.Equal(("WD", 0), _repo.LastCodeCheck);
    }

    // ---- UpdateAsync ----

    [Fact]
    public async Task Update_Valid_CopiesNormalizedFieldsToExisting()
    {
        var se = _repo.Seed("SE", "Cũ");

        var result = await _service.UpdateAsync(new Major { MajorId = se.MajorId, Code = " sea ", Name = " Mới ", Description = "Mô tả" });

        Assert.Equal(MajorResult.Success, result);
        Assert.Equal(1, _repo.UpdateCalls);
        Assert.Equal(("SEA", "Mới", "Mô tả"), (se.Code, se.Name, se.Description));
    }

    [Fact]
    public async Task Update_KeepOwnCode_ExcludesItselfFromDuplicateCheck()
    {
        var se = _repo.Seed("SE");

        var result = await _service.UpdateAsync(new Major { MajorId = se.MajorId, Code = "se", Name = "KTPM" });

        Assert.Equal(MajorResult.Success, result);
        Assert.Equal(("SE", se.MajorId), _repo.LastCodeCheck);
    }

    [Fact]
    public async Task Update_ToCodeOfAnotherMajor_ReturnsDuplicateCode_AndKeepsOldValues()
    {
        _repo.Seed("IT");
        var se = _repo.Seed("SE", "KTPM");

        var result = await _service.UpdateAsync(new Major { MajorId = se.MajorId, Code = "it", Name = "Đổi" });

        Assert.Equal(MajorResult.DuplicateCode, result);
        Assert.Equal(0, _repo.UpdateCalls);
        Assert.Equal(("SE", "KTPM"), (se.Code, se.Name));
    }

    [Fact]
    public async Task Update_UnknownId_ReturnsNotFound()
    {
        var result = await _service.UpdateAsync(new Major { MajorId = 999, Code = "X", Name = "X" });

        Assert.Equal(MajorResult.NotFound, result);
        Assert.Equal(0, _repo.UpdateCalls);
    }

    // ---- DeleteAsync ----

    [Fact]
    public async Task Delete_UnusedMajor_Deletes()
    {
        var wd = _repo.Seed("WD");

        Assert.Equal(MajorResult.Success, await _service.DeleteAsync(wd.MajorId));
        Assert.Equal(1, _repo.DeleteCalls);
        Assert.Empty(_repo.Majors);
    }

    [Fact]
    public async Task Delete_MajorInUse_ReturnsInUse_AndDoesNotDelete()
    {
        var it = _repo.Seed("IT");
        _repo.InUseIds.Add(it.MajorId);

        Assert.Equal(MajorResult.InUse, await _service.DeleteAsync(it.MajorId));
        Assert.Equal(0, _repo.DeleteCalls);
    }

    [Fact]
    public async Task Delete_UnknownId_ReturnsNotFound()
    {
        Assert.Equal(MajorResult.NotFound, await _service.DeleteAsync(999));
        Assert.Equal(0, _repo.DeleteCalls);
    }
}
