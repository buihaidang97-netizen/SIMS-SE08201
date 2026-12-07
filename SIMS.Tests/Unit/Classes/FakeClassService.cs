using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Unit.Classes;

/// <summary>Service giả trả kết quả cố định để test ClassController không cần tầng dưới.</summary>
internal sealed class FakeClassService : IClassService
{
    public List<ClassListItemDto> List { get; set; } = [];
    public ClassDetailDto? Detail { get; set; }
    public ClassRoom? ById { get; set; }
    public ClassSessionEditDto? Session { get; set; }
    public List<ScheduleConflictDto> Busy { get; set; } = [];
    public ClassOperationResult NextResult { get; set; } = new(ClassResult.Success, ClassId: 7);
    public ClassResult NextDeleteResult { get; set; } = ClassResult.Success;
    public ClassFormOptions Options { get; set; } = new([new(1, "IT — CNTT")], [new(10, "WEB301 — Web", 1)], [], [new(1, "P101", 40)], []);

    public int WriteCalls { get; private set; }
    public ClassRoom? LastInfo { get; private set; }
    public ClassScheduleRequest? LastSchedule { get; private set; }
    public RescheduleRequest? LastReschedule { get; private set; }
    public int? LastActor { get; private set; }

    public Task<List<ClassListItemDto>> GetAllAsync() => Task.FromResult(List);

    public ClassListViewModel ListPage { get; set; } = new([], null, null, null, null, ClassQuickFilter.All,
        new Dictionary<ClassQuickFilter, int>(), [], [], [], 0);
    public (string? Search, int? Major, int? Subject, string? Semester, ClassQuickFilter Filter)? LastListQuery { get; private set; }
    public Task<ClassListViewModel> GetListAsync(string? search, int? major = null, int? subject = null, string? semester = null,
        ClassQuickFilter filter = ClassQuickFilter.All)
    {
        LastListQuery = (search, major, subject, semester, filter);
        return Task.FromResult(ListPage);
    }
    public Task<ClassDetailDto?> GetDetailAsync(int classId) => Task.FromResult(Detail?.ClassId == classId ? Detail : null);
    public Task<ClassRoom?> GetByIdAsync(int classId) => Task.FromResult(ById?.ClassId == classId ? ById : null);
    public Task<ClassFormOptions> GetFormOptionsAsync() => Task.FromResult(Options);
    public Task<List<ScheduleConflictDto>> GetBusyAsync(int? roomId, int? teacherId, DateTime from, DateTime to, int? excludeClassId = null) => Task.FromResult(Busy);
    public Task<ClassSessionEditDto?> GetSessionAsync(int sessionId) => Task.FromResult(Session?.SessionId == sessionId ? Session : null);

    public Task<ClassOperationResult> CreateAsync(ClassRoom info, ClassScheduleRequest schedule)
    {
        WriteCalls++;
        LastInfo = info;
        LastSchedule = schedule;
        return Task.FromResult(NextResult);
    }

    public Task<ClassOperationResult> UpdateAsync(ClassRoom info)
    {
        WriteCalls++;
        LastInfo = info;
        return Task.FromResult(NextResult);
    }

    public Task<ClassResult> DeleteAsync(int classId)
    {
        WriteCalls++;
        return Task.FromResult(NextDeleteResult);
    }

    public Task<ClassOperationResult> RescheduleAsync(int actorUserId, RescheduleRequest request)
    {
        WriteCalls++;
        LastActor = actorUserId;
        LastReschedule = request;
        return Task.FromResult(NextResult);
    }
}
