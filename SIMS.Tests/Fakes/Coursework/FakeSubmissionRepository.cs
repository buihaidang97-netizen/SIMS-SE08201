using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Fakes.Coursework;

public sealed class FakeSubmissionRepository(CourseworkStore store) : ISubmissionRepository
{
    public Task<List<StudentAssignmentRowDto>> ListForStudentAsync(int studentId) =>
        Task.FromResult(store.Assignments
            .Select(a =>
            {
                var room = store.Classes.Single(c => c.ClassId == a.ClassId);
                var s = store.Submissions.FirstOrDefault(x => x.AssignmentId == a.AssignmentId && x.UserId == studentId);
                var enrolled = store.IsActiveStudent(studentId, room.ClassId);
                return (enrolled || s != null)
                    ? new StudentAssignmentRowDto(a.AssignmentId, a.Title, a.Type, room.ClassId, room.Code, "Môn", a.Deadline, a.MaxScore,
                        a.GradesPublishedAt, enrolled, s?.SubmissionId, s?.SubmittedAt, s?.Score, s?.Feedback, s?.SubmitFilePath)
                    : null;
            })
            .OfType<StudentAssignmentRowDto>().ToList());

    public Task<int> GetActiveCreditsAsync(int studentId) => Task.FromResult(3);

    public Task<Submission?> FindAsync(int assignmentId, int studentId) =>
        Task.FromResult(store.Submissions.FirstOrDefault(s => s.AssignmentId == assignmentId && s.UserId == studentId));

    public Task<Submission?> FindByIdAsync(int submissionId) =>
        Task.FromResult(store.Submissions.FirstOrDefault(s => s.SubmissionId == submissionId));

    public Task<SubmissionInfoDto?> GetInfoAsync(int submissionId)
    {
        var s = store.Submissions.FirstOrDefault(x => x.SubmissionId == submissionId);
        if (s == null) return Task.FromResult<SubmissionInfoDto?>(null);
        var u = store.Users.Single(x => x.UserId == s.UserId);
        return Task.FromResult<SubmissionInfoDto?>(new SubmissionInfoDto(s.SubmissionId, s.AssignmentId, u.UserId, u.FullName,
            u.StudentCode, u.Email, s.Content, s.SubmitFilePath, s.SubmittedAt, s.Score, s.Feedback, s.GradedAt, s.GradedCanvasPath));
    }

    public Task<List<SubmissionDetail>> GetDetailsAsync(int submissionId) =>
        Task.FromResult(store.Details.Where(d => d.SubmissionId == submissionId).ToList());

    public Task<List<GradingRowDto>> GetGradingRowsAsync(int assignmentId, int classId)
    {
        var roster = store.Users.Where(u => store.IsActiveStudent(u.UserId, classId)).Select(u => u.UserId);
        var submitted = store.Submissions.Where(s => s.AssignmentId == assignmentId).Select(s => s.UserId);
        return Task.FromResult(roster.Union(submitted).Select(id =>
        {
            var u = store.Users.Single(x => x.UserId == id);
            var s = store.Submissions.FirstOrDefault(x => x.AssignmentId == assignmentId && x.UserId == id);
            return new GradingRowDto(u.UserId, u.FullName, u.StudentCode, u.Email, store.IsActiveStudent(id, classId),
                s?.SubmissionId, s?.SubmittedAt, s?.SubmitFilePath, s?.Score);
        }).OrderBy(r => r.FullName).ToList());
    }

    public Task<bool> TryAddAsync(Submission submission, IReadOnlyList<SubmissionDetail> details)
    {
        if (store.Submissions.Any(s => s.AssignmentId == submission.AssignmentId && s.UserId == submission.UserId))
            return Task.FromResult(false);
        submission.SubmissionId = store.NextId++;
        store.Submissions.Add(submission);
        foreach (var detail in details)
        {
            detail.SubmissionId = submission.SubmissionId;
            store.Details.Add(detail);
        }
        return Task.FromResult(true);
    }

    public Task SaveChangesAsync() => Task.CompletedTask;
}
