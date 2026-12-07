using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Tests.Unit.TeacherClasses;

/// <summary>Service giả trả kết quả cố định để test TeacherClassController.</summary>
internal sealed class FakeTeacherClassService : ITeacherClassService
{
    public TeacherClassListViewModel List { get; set; } = new([], null, null, [], 0);
    public TeacherClassOutcome<TeacherClassDetailViewModel> NextDetail { get; set; } = new(TeacherClassResult.Success, Detail());
    public TeacherClassOutcome<TeacherClassDetailViewModel> NextSave { get; set; } = new(TeacherClassResult.Success, Detail(), "Đã lưu điểm danh 2 sinh viên.");

    public (int Teacher, string? Search, int? Major)? LastList { get; private set; }
    public (int Teacher, int ClassId, int? Session)? LastDetail { get; private set; }
    public (int Teacher, TeacherAttendanceForm Form)? LastSave { get; private set; }

    public static TeacherClassDetailViewModel Detail() =>
        new(7, "SE1801", "WEB301", "Web", "SE", "Kỹ thuật phần mềm", 1, "Thứ 2 · Ca 2", 0, null, [], [], null);

    public Task<TeacherClassListViewModel> GetListAsync(int teacherId, string? search, int? majorFilter)
    {
        LastList = (teacherId, search, majorFilter);
        return Task.FromResult(List);
    }

    public Task<TeacherClassOutcome<TeacherClassDetailViewModel>> GetDetailAsync(int teacherId, int classId, int? sessionId)
    {
        LastDetail = (teacherId, classId, sessionId);
        return Task.FromResult(NextDetail);
    }

    public Task<TeacherClassOutcome<TeacherClassDetailViewModel>> SaveAttendanceAsync(int teacherId, TeacherAttendanceForm form)
    {
        LastSave = (teacherId, form);
        return Task.FromResult(NextSave);
    }
}
