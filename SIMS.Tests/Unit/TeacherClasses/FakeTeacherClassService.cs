using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Tests.Unit.TeacherClasses;

/// <summary>Service giả trả kết quả cố định để test TeacherClassController.</summary>
internal sealed class FakeTeacherClassService : ITeacherClassService
{
    public TeacherClassListViewModel List { get; set; } = new([], null, null, [], 0);
    public TeacherClassOutcome<TeacherClassDetailViewModel> NextDetail { get; set; } = new(TeacherClassResult.Success, Detail());

    public (int Teacher, string? Search, int? Major)? LastList { get; private set; }
    public (int Teacher, int ClassId)? LastDetail { get; private set; }

    public static TeacherClassDetailViewModel Detail() =>
        new(7, "SE1801", "WEB301", "Web", "SE", "Kỹ thuật phần mềm", 1, "Thứ 2 · Ca 2", 0, null, [], []);

    public TeacherClassQuickFilter LastQuickFilter { get; private set; }

    public Task<TeacherClassListViewModel> GetListAsync(int teacherId, string? search, int? majorFilter,
        TeacherClassQuickFilter quickFilter = TeacherClassQuickFilter.All)
    {
        LastList = (teacherId, search, majorFilter);
        LastQuickFilter = quickFilter;
        return Task.FromResult(List);
    }

    public Task<TeacherClassOutcome<TeacherClassDetailViewModel>> GetDetailAsync(int teacherId, int classId)
    {
        LastDetail = (teacherId, classId);
        return Task.FromResult(NextDetail);
    }

}
