using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Tests.Unit.TeacherClasses;

/// <summary>Repository giả trong RAM cho TeacherClassService.</summary>
internal sealed class FakeTeacherClassRepository : ITeacherClassRepository
{
    public List<TeacherClassRow> Classes { get; } = [];
    public Dictionary<int, int> ClassTeacher { get; } = [];
    public Dictionary<int, TeacherClassHeadRow> Heads { get; } = [];
    public Dictionary<int, List<TeacherClassSessionDto>> Sessions { get; } = [];
    public Dictionary<int, List<TeacherClassStudentDto>> Students { get; } = [];

    public Task<List<TeacherClassRow>> GetClassesAsync(int teacherId) =>
        Task.FromResult(Classes.Where(c => ClassTeacher.GetValueOrDefault(c.ClassId) == teacherId).ToList());

    public Task<TeacherClassHeadRow?> GetHeadAsync(int classId) => Task.FromResult(Heads.GetValueOrDefault(classId));

    public Task<List<TeacherClassSessionDto>> GetSessionsAsync(int classId) =>
        Task.FromResult(Sessions.GetValueOrDefault(classId)?.ToList() ?? []);

    public Task<List<TeacherClassStudentDto>> GetStudentsAsync(int classId) =>
        Task.FromResult(Students.GetValueOrDefault(classId)?.ToList() ?? []);
}
