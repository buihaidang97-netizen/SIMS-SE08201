using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Unit.Subjects;

/// <summary>Repository giả trong RAM để test SubjectService độc lập với database.</summary>
internal sealed class FakeSubjectRepository : ISubjectRepository
{
    public List<Subject> Subjects { get; } = [];
    public HashSet<int> MajorIds { get; } = [1, 2];
    public HashSet<int> InUseIds { get; } = [];
    public List<SubjectListItemDto> ListResult { get; set; } = [];
    public List<SubjectOptionDto> MajorOptionsResult { get; set; } = [];

    public int AddCalls { get; private set; }
    public int UpdateCalls { get; private set; }
    public int DeleteCalls { get; private set; }
    public int? LastPreviousMajorId { get; private set; }
    public int? LastOptionsExcludeId { get; private set; }
    public (string Code, int ExcludeId)? LastCodeCheck { get; private set; }

    private int _nextId = 1;

    public Subject Seed(string code, int majorId = 1, int? prerequisiteId = null)
    {
        var subject = new Subject { SubjectId = _nextId++, Code = code, Name = "Môn " + code, Credits = 3, MajorId = majorId, PrerequisiteId = prerequisiteId };
        Subjects.Add(subject);
        return subject;
    }

    public Task<List<SubjectListItemDto>> GetAllAsync() => Task.FromResult(ListResult);
    public Task<List<SubjectListItemDto>> GetListWithClassCountsAsync() => Task.FromResult(ListResult);
    public List<SubjectClassSpan> ClassSpans { get; set; } = [];
    public Task<List<SubjectClassSpan>> GetClassSpansAsync() => Task.FromResult(ClassSpans);
    public Task<Subject?> GetByIdAsync(int id) => Task.FromResult(Subjects.FirstOrDefault(s => s.SubjectId == id));

    public Task<bool> CodeExistsAsync(string code, int excludeSubjectId = 0)
    {
        LastCodeCheck = (code, excludeSubjectId);
        return Task.FromResult(Subjects.Any(s => s.SubjectId != excludeSubjectId
                                                 && string.Equals(s.Code, code, StringComparison.OrdinalIgnoreCase)));
    }

    public Task<bool> MajorExistsAsync(int majorId) => Task.FromResult(MajorIds.Contains(majorId));
    public Task<bool> SubjectExistsAsync(int subjectId) => Task.FromResult(Subjects.Any(s => s.SubjectId == subjectId));
    public Task<List<SubjectOptionDto>> GetMajorOptionsAsync() => Task.FromResult(MajorOptionsResult);

    public Task<List<SubjectOptionDto>> GetSubjectOptionsAsync(int excludeSubjectId = 0)
    {
        LastOptionsExcludeId = excludeSubjectId;
        return Task.FromResult(Subjects.Where(s => s.SubjectId != excludeSubjectId)
            .Select(s => new SubjectOptionDto(s.SubjectId, s.Code)).ToList());
    }

    public Task<bool> IsInUseAsync(int subjectId) => Task.FromResult(InUseIds.Contains(subjectId));

    public Task AddAsync(Subject subject)
    {
        AddCalls++;
        subject.SubjectId = _nextId++;
        Subjects.Add(subject);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Subject subject, int previousMajorId)
    {
        UpdateCalls++;
        LastPreviousMajorId = previousMajorId;
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Subject subject)
    {
        DeleteCalls++;
        Subjects.Remove(subject);
        return Task.CompletedTask;
    }
}
