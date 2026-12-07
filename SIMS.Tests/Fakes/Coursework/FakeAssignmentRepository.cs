using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Fakes.Coursework;

public sealed class FakeAssignmentRepository(CourseworkStore store) : IAssignmentRepository
{
    public int AddCalls { get; private set; }

    public Task<List<CourseClassOptionDto>> GetClassOptionsAsync(int? teacherId) =>
        Task.FromResult(store.Classes.Where(c => teacherId == null || c.TeacherId == teacherId)
            .Select(c =>
            {
                var subject = store.Subjects.Single(s => s.SubjectId == c.SubjectId);
                return new CourseClassOptionDto(c.ClassId, c.Code, subject.SubjectId, subject.Code, subject.Name);
            }).ToList());

    public Task<(bool Exists, int? TeacherId)> GetClassOwnerAsync(int classId)
    {
        var room = store.Classes.FirstOrDefault(c => c.ClassId == classId);
        return Task.FromResult(room == null ? (false, (int?)null) : (true, room.TeacherId));
    }

    public Task<List<AssignmentListItemDto>> ListAsync(int? teacherId, AssignmentFilter filter) =>
        Task.FromResult(store.Assignments
            .Select(a => (a, room: store.Classes.Single(c => c.ClassId == a.ClassId)))
            .Where(x => teacherId == null || x.room.TeacherId == teacherId)
            .Select(x => new AssignmentListItemDto(x.a.AssignmentId, x.a.Title, x.a.Type, x.room.ClassId, x.room.Code, "",
                x.a.Deadline, x.a.MaxScore, 0, 0, 0)).ToList());

    public Task<AssignmentDetailDto?> GetDetailAsync(int assignmentId)
    {
        var a = store.Assignments.FirstOrDefault(x => x.AssignmentId == assignmentId);
        if (a == null) return Task.FromResult<AssignmentDetailDto?>(null);
        var room = store.Classes.Single(c => c.ClassId == a.ClassId);
        var subject = store.Subjects.Single(s => s.SubjectId == room.SubjectId);
        return Task.FromResult<AssignmentDetailDto?>(new AssignmentDetailDto(a.AssignmentId, room.ClassId, room.Code, subject.SubjectId,
            subject.Name, room.TeacherId, null, a.Title, a.Type, a.Description, a.Deadline, a.MaxScore, a.AttachmentPath,
            a.ShowAnswers, a.GradesPublishedAt));
    }

    public Task<AssignmentCountsDto> GetCountsAsync(int assignmentId, int classId) =>
        Task.FromResult(new AssignmentCountsDto(
            store.Enrollments.Count(e => e.ClassId == classId && store.IsActiveStudent(e.UserId, classId)),
            store.Submissions.Count(s => s.AssignmentId == assignmentId),
            store.Submissions.Count(s => s.AssignmentId == assignmentId && s.Score != null)));

    public Task<List<Question>> GetQuestionsAsync(int assignmentId) =>
        Task.FromResult(store.Questions.Where(q => q.AssignmentId == assignmentId).OrderBy(q => q.QuestionId).ToList());

    public Task<bool> HasSubmissionsAsync(int assignmentId) =>
        Task.FromResult(store.Submissions.Any(s => s.AssignmentId == assignmentId));

    public Task<Assignment?> FindAsync(int assignmentId) =>
        Task.FromResult(store.Assignments.FirstOrDefault(a => a.AssignmentId == assignmentId));

    public Task AddAsync(Assignment assignment, IReadOnlyList<Question> questions)
    {
        AddCalls++;
        assignment.AssignmentId = store.NextId++;
        store.Assignments.Add(assignment);
        SaveQuestions(assignment.AssignmentId, questions);
        return Task.CompletedTask;
    }

    public Task UpdateAsync(Assignment assignment, IReadOnlyList<Question>? replaceQuestions)
    {
        if (replaceQuestions != null)
        {
            store.Questions.RemoveAll(q => q.AssignmentId == assignment.AssignmentId);
            SaveQuestions(assignment.AssignmentId, replaceQuestions);
        }
        return Task.CompletedTask;
    }

    public Task DeleteAsync(Assignment assignment)
    {
        store.Questions.RemoveAll(q => q.AssignmentId == assignment.AssignmentId);
        store.Assignments.Remove(assignment);
        return Task.CompletedTask;
    }

    public Task SaveChangesAsync() => Task.CompletedTask;

    public Task<bool> IsActiveStudentAsync(int studentId, int classId) =>
        Task.FromResult(store.IsActiveStudent(studentId, classId));

    private void SaveQuestions(int assignmentId, IEnumerable<Question> questions)
    {
        foreach (var question in questions)
        {
            question.AssignmentId = assignmentId;
            question.QuestionId = store.NextId++;
            store.Questions.Add(question);
        }
    }
}
