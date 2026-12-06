using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Unit.Majors;

/// <summary>Repository giả trong RAM để test MajorService độc lập với database.</summary>
internal sealed class FakeMajorRepository : IMajorRepository
{
    public List<Major> Majors { get; } = [];
    public HashSet<int> InUseIds { get; } = [];
    public List<MajorListItemDto> ListResult { get; set; } = [];

    public int AddCalls { get; private set; }
    public int UpdateCalls { get; private set; }
    public int DeleteCalls { get; private set; }
    public (string Code, int ExcludeId)? LastCodeCheck { get; private set; }

    private int _nextId = 1;

    public Major Seed(string code, string name = "Ngành")
    {
        var major = new Major { MajorId = _nextId++, Code = code, Name = name };
        Majors.Add(major);
        return major;
    }

    public Task<List<MajorListItemDto>> GetAllWithCountsAsync() => Task.FromResult(ListResult);

    public Task<Major?> GetByIdAsync(int id) => Task.FromResult(Majors.FirstOrDefault(m => m.MajorId == id));

    public Task<bool> CodeExistsAsync(string code, int excludeMajorId = 0)
    {
        LastCodeCheck = (code, excludeMajorId);
        return Task.FromResult(Majors.Any(m => m.MajorId != excludeMajorId
                                               && string.Equals(m.Code, code, StringComparison.OrdinalIgnoreCase)));
    }

    public Task<bool> IsInUseAsync(int majorId) => Task.FromResult(InUseIds.Contains(majorId));

    public Task AddAsync(Major major)
    {
        AddCalls++;
        major.MajorId = _nextId++;
        Majors.Add(major);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Major major)
    {
        UpdateCalls++;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Major major)
    {
        DeleteCalls++;
        Majors.Remove(major);
        return Task.CompletedTask;
    }
}
