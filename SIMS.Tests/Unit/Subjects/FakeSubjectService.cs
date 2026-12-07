using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Unit.Subjects;

/// <summary>Service giả trả kết quả cố định để test SubjectController không cần tầng dưới.</summary>
internal sealed class FakeSubjectService : ISubjectService
{
    public List<SubjectListItemDto> List { get; set; } = [];
    public Subject? ById { get; set; }
    public SubjectResult NextResult { get; set; } = SubjectResult.Success;
    public List<SubjectOptionDto> MajorOptions { get; set; } = [new(1, "IT — CNTT")];
    public List<SubjectOptionDto> PrerequisiteOptions { get; set; } = [new(9, "PRF192 — Lập trình cơ bản")];

    public Subject? LastCreated { get; private set; }
    public Subject? LastUpdated { get; private set; }
    public int? LastDeletedId { get; private set; }
    public int? LastOptionsExcludeId { get; private set; }
    public int WriteCalls { get; private set; }

    public Task<List<SubjectListItemDto>> GetAllAsync() => Task.FromResult(List);

    public SubjectListViewModel ListPage { get; set; } = new([], null, null, null, SubjectQuickFilter.All,
        new Dictionary<SubjectQuickFilter, int>(), [], [], 0);
    public (string? Search, int? Major, int? Credits, SubjectQuickFilter Filter)? LastListQuery { get; private set; }
    public Task<SubjectListViewModel> GetListAsync(string? search, int? major = null, int? credits = null, SubjectQuickFilter filter = SubjectQuickFilter.All)
    {
        LastListQuery = (search, major, credits, filter);
        return Task.FromResult(ListPage);
    }
    public Task<Subject?> GetByIdAsync(int id) => Task.FromResult(ById?.SubjectId == id ? ById : null);
    public Task<List<SubjectOptionDto>> GetMajorOptionsAsync() => Task.FromResult(MajorOptions);

    public Task<List<SubjectOptionDto>> GetPrerequisiteOptionsAsync(int excludeSubjectId = 0)
    {
        LastOptionsExcludeId = excludeSubjectId;
        return Task.FromResult(PrerequisiteOptions);
    }

    public Task<SubjectResult> CreateAsync(Subject subject)
    {
        WriteCalls++;
        LastCreated = subject;
        return Task.FromResult(NextResult);
    }

    public Task<SubjectResult> UpdateAsync(Subject subject)
    {
        WriteCalls++;
        LastUpdated = subject;
        return Task.FromResult(NextResult);
    }

    public Task<SubjectResult> DeleteAsync(int id)
    {
        WriteCalls++;
        LastDeletedId = id;
        return Task.FromResult(NextResult);
    }
}
