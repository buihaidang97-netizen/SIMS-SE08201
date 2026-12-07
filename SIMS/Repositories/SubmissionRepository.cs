using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

public class SubmissionRepository : ISubmissionRepository
{
    private readonly SimsDbContext _db;

    public SubmissionRepository(SimsDbContext db)
    {
        _db = db;
    }

    public Task<List<StudentAssignmentRowDto>> ListForStudentAsync(int studentId)
    {
        var enrolledClasses = _db.ActiveStudentEnrollments().Where(e => e.UserId == studentId).Select(e => e.ClassId);
        return (from assignment in _db.Assignments.AsNoTracking()
                join room in _db.ClassRooms.AsNoTracking() on assignment.ClassId equals room.ClassId
                join subject in _db.Subjects.AsNoTracking() on room.SubjectId equals subject.SubjectId
                join submission in _db.Submissions.AsNoTracking().Where(s => s.UserId == studentId)
                    on assignment.AssignmentId equals submission.AssignmentId into submissions
                from submission in submissions.DefaultIfEmpty()
                let enrolled = enrolledClasses.Contains(room.ClassId)
                where enrolled || submission != null
                orderby assignment.Deadline descending, assignment.AssignmentId descending
                select new StudentAssignmentRowDto(
                    assignment.AssignmentId, assignment.Title, assignment.Type, room.ClassId, room.Code, subject.Name,
                    assignment.Deadline, assignment.MaxScore, assignment.GradesPublishedAt, enrolled,
                    submission == null ? null : submission.SubmissionId,
                    submission == null ? null : submission.SubmittedAt,
                    submission == null ? null : submission.Score,
                    submission == null ? null : submission.Feedback,
                    submission == null ? null : submission.SubmitFilePath))
            .ToListAsync();
    }

    public async Task<int> GetActiveCreditsAsync(int studentId) =>
        await (from enrollment in _db.ActiveStudentEnrollments()
               join room in _db.ClassRooms.AsNoTracking() on enrollment.ClassId equals room.ClassId
               join subject in _db.Subjects.AsNoTracking() on room.SubjectId equals subject.SubjectId
               where enrollment.UserId == studentId
               select (int?)subject.Credits).SumAsync() ?? 0;

    public Task<Submission?> FindAsync(int assignmentId, int studentId) =>
        _db.Submissions.SingleOrDefaultAsync(s => s.AssignmentId == assignmentId && s.UserId == studentId);

    public Task<Submission?> FindByIdAsync(int submissionId) =>
        _db.Submissions.SingleOrDefaultAsync(s => s.SubmissionId == submissionId);

    public Task<SubmissionInfoDto?> GetInfoAsync(int submissionId) =>
        (from submission in _db.Submissions.AsNoTracking()
         join user in _db.Users.AsNoTracking() on submission.UserId equals user.UserId
         where submission.SubmissionId == submissionId
         select new SubmissionInfoDto(submission.SubmissionId, submission.AssignmentId, user.UserId, user.FullName,
             user.StudentCode, user.Email, submission.Content, submission.SubmitFilePath, submission.SubmittedAt,
             submission.Score, submission.Feedback, submission.GradedAt, submission.GradedCanvasPath))
        .SingleOrDefaultAsync();

    public Task<List<SubmissionDetail>> GetDetailsAsync(int submissionId) =>
        _db.SubmissionDetails.AsNoTracking().Where(d => d.SubmissionId == submissionId).ToListAsync();

    public async Task<List<GradingRowDto>> GetGradingRowsAsync(int assignmentId, int classId)
    {
        var submissions = _db.Submissions.AsNoTracking().Where(s => s.AssignmentId == assignmentId);

        var roster = await (from enrollment in _db.ActiveStudentEnrollments()
                            join user in _db.Users.AsNoTracking() on enrollment.UserId equals user.UserId
                            join submission in submissions on user.UserId equals submission.UserId into userSubmissions
                            from submission in userSubmissions.DefaultIfEmpty()
                            where enrollment.ClassId == classId
                            select new GradingRowDto(user.UserId, user.FullName, user.StudentCode, user.Email, true,
                                submission == null ? null : submission.SubmissionId,
                                submission == null ? null : submission.SubmittedAt,
                                submission == null ? null : submission.SubmitFilePath,
                                submission == null ? null : submission.Score))
            .ToListAsync();

        var rosterIds = roster.Select(r => r.StudentId).ToHashSet();
        var leftClass = await (from submission in submissions
                               join user in _db.Users.AsNoTracking() on submission.UserId equals user.UserId
                               select new GradingRowDto(user.UserId, user.FullName, user.StudentCode, user.Email, false,
                                   submission.SubmissionId, submission.SubmittedAt, submission.SubmitFilePath, submission.Score))
            .ToListAsync();

        return roster
            .Concat(leftClass.Where(r => !rosterIds.Contains(r.StudentId)))
            .OrderBy(r => r.FullName, StringComparer.CurrentCulture).ThenBy(r => r.StudentId)
            .ToList();
    }

    public async Task<bool> TryAddAsync(Submission submission, IReadOnlyList<SubmissionDetail> details)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            _db.Submissions.Add(submission);
            await _db.SaveChangesAsync();
            foreach (var detail in details)
                detail.SubmissionId = submission.SubmissionId;
            _db.SubmissionDetails.AddRange(details);
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
        {
            // Unique (UserId, AssignmentId): một request khác đã nộp trước. Bỏ các entity chưa lưu để không lưu lại sau.
            _db.Entry(submission).State = EntityState.Detached;
            foreach (var detail in details)
                _db.Entry(detail).State = EntityState.Detached;
            return false;
        }
    }

    public Task SaveChangesAsync() => _db.SaveChangesAsync();
}
