using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Unit.Majors;

/// <summary>Service giả trả kết quả cố định để test MajorController không cần tầng dưới.</summary>
internal sealed class FakeMajorService : IMajorService
{
    public List<MajorListItemDto> List { get; set; } = [];
    public Major? ById { get; set; }
    public MajorResult NextResult { get; set; } = MajorResult.Success;

    public Major? LastCreated { get; private set; }
    public Major? LastUpdated { get; private set; }
    public int? LastDeletedId { get; private set; }
    public int WriteCalls { get; private set; }

    public Task<List<MajorListItemDto>> GetAllAsync() => Task.FromResult(List);

    public MajorListViewModel ListPage { get; set; } = new([], null, MajorSort.Code, MajorQuickFilter.All, new Dictionary<MajorQuickFilter, int>(), 0);
    public (string? Search, MajorSort Sort, MajorQuickFilter Filter)? LastListQuery { get; private set; }
    public Task<MajorListViewModel> GetListAsync(string? search, MajorSort sort = MajorSort.Code, MajorQuickFilter filter = MajorQuickFilter.All)
    {
        LastListQuery = (search, sort, filter);
        return Task.FromResult(ListPage);
    }
    public Task<Major?> GetByIdAsync(int id) => Task.FromResult(ById?.MajorId == id ? ById : null);

    public Task<MajorResult> CreateAsync(Major major)
    {
        WriteCalls++;
        LastCreated = major;
        return Task.FromResult(NextResult);
    }

    public Task<MajorResult> UpdateAsync(Major major)
    {
        WriteCalls++;
        LastUpdated = major;
        return Task.FromResult(NextResult);
    }

    public Task<MajorResult> DeleteAsync(int id)
    {
        WriteCalls++;
        LastDeletedId = id;
        return Task.FromResult(NextResult);
    }
}
