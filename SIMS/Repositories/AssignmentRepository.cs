using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

public class AssignmentRepository : IAssignmentRepository
{
    private readonly SimsDbContext _db;

    public AssignmentRepository(SimsDbContext db)
    {
        _db = db;
    }

    public Task<List<CourseClassOptionDto>> GetClassOptionsAsync(int? teacherId) =>
        (from room in _db.ClassRooms.AsNoTracking()
         join subject in _db.Subjects.AsNoTracking() on room.SubjectId equals subject.SubjectId
         where teacherId == null || room.TeacherId == teacherId
         orderby room.Code
         select new CourseClassOptionDto(room.ClassId, room.Code, subject.SubjectId, subject.Code, subject.Name))
        .ToListAsync();

    public async Task<(bool Exists, int? TeacherId)> GetClassOwnerAsync(int classId)
    {
        var room = await _db.ClassRooms.AsNoTracking()
            .Where(c => c.ClassId == classId)
            .Select(c => new { c.TeacherId })
            .SingleOrDefaultAsync();
        return room == null ? (false, null) : (true, room.TeacherId);
    }

    public async Task<List<AssignmentListItemDto>> ListAsync(int? teacherId, AssignmentFilter filter)
    {
        var active = _db.ActiveStudentEnrollments();
        var search = filter.Search?.Trim();
        var query =
            from assignment in _db.Assignments.AsNoTracking()
            join room in _db.ClassRooms.AsNoTracking() on assignment.ClassId equals room.ClassId
            join subject in _db.Subjects.AsNoTracking() on room.SubjectId equals subject.SubjectId
            where teacherId == null || room.TeacherId == teacherId
            select new { assignment, room, subject };

        if (filter.ClassId is > 0)
            query = query.Where(x => x.room.ClassId == filter.ClassId);
        if (!string.IsNullOrWhiteSpace(filter.Type))
            query = query.Where(x => x.assignment.Type == filter.Type);
        if (!string.IsNullOrEmpty(search))
            query = query.Where(x => x.assignment.Title.Contains(search) || x.room.Code.Contains(search));

        return await query
            .OrderByDescending(x => x.assignment.Deadline).ThenByDescending(x => x.assignment.AssignmentId)
            .Select(x => new AssignmentListItemDto(
                x.assignment.AssignmentId, x.assignment.Title, x.assignment.Type, x.room.ClassId, x.room.Code, x.subject.Name,
                x.assignment.Deadline, x.assignment.MaxScore,
                active.Count(e => e.ClassId == x.room.ClassId),
                _db.Submissions.Count(s => s.AssignmentId == x.assignment.AssignmentId),
                _db.Submissions.Count(s => s.AssignmentId == x.assignment.AssignmentId && s.Score != null)))
            .ToListAsync();
    }

    public Task<AssignmentDetailDto?> GetDetailAsync(int assignmentId) =>
        (from assignment in _db.Assignments.AsNoTracking()
         join room in _db.ClassRooms.AsNoTracking() on assignment.ClassId equals room.ClassId
         join subject in _db.Subjects.AsNoTracking() on room.SubjectId equals subject.SubjectId
         join teacher in _db.Users.AsNoTracking() on room.TeacherId equals teacher.UserId into teachers
         from teacher in teachers.DefaultIfEmpty()
         where assignment.AssignmentId == assignmentId
         select new AssignmentDetailDto(
             assignment.AssignmentId, room.ClassId, room.Code, subject.SubjectId, subject.Name, room.TeacherId,
             teacher == null ? null : teacher.FullName, assignment.Title, assignment.Type, assignment.Description,
             assignment.Deadline, assignment.MaxScore, assignment.AttachmentPath, assignment.ShowAnswers,
             assignment.GradesPublishedAt))
        .SingleOrDefaultAsync();

    public async Task<AssignmentCountsDto> GetCountsAsync(int assignmentId, int classId)
    {
        var students = await _db.ActiveStudentEnrollments().CountAsync(e => e.ClassId == classId);
        var submitted = await _db.Submissions.CountAsync(s => s.AssignmentId == assignmentId);
        var graded = await _db.Submissions.CountAsync(s => s.AssignmentId == assignmentId && s.Score != null);
        return new AssignmentCountsDto(students, submitted, graded);
    }

    public Task<List<Question>> GetQuestionsAsync(int assignmentId) =>
        _db.Questions.AsNoTracking()
            .Where(q => q.AssignmentId == assignmentId)
            .OrderBy(q => q.QuestionId)
            .ToListAsync();

    public Task<bool> HasSubmissionsAsync(int assignmentId) =>
        _db.Submissions.AnyAsync(s => s.AssignmentId == assignmentId);

    public Task<Assignment?> FindAsync(int assignmentId) =>
        _db.Assignments.SingleOrDefaultAsync(a => a.AssignmentId == assignmentId);

    public async Task AddAsync(Assignment assignment, IReadOnlyList<Question> questions)
    {
        // Câu hỏi cần AssignmentId sinh ra từ lần lưu đầu nên phải lưu hai lần trong cùng transaction.
        await using var transaction = await _db.Database.BeginTransactionAsync();
        _db.Assignments.Add(assignment);
        await _db.SaveChangesAsync();

        foreach (var question in questions)
            question.AssignmentId = assignment.AssignmentId;
        _db.Questions.AddRange(questions);
        await _db.SaveChangesAsync();

        await transaction.CommitAsync();
    }

    public async Task UpdateAsync(Assignment assignment, IReadOnlyList<Question>? replaceQuestions)
    {
        await using var transaction = await _db.Database.BeginTransactionAsync();
        if (replaceQuestions != null)
        {
            var old = await _db.Questions.Where(q => q.AssignmentId == assignment.AssignmentId).ToListAsync();
            _db.Questions.RemoveRange(old);
            foreach (var question in replaceQuestions)
                question.AssignmentId = assignment.AssignmentId;
            _db.Questions.AddRange(replaceQuestions);
        }

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public async Task DeleteAsync(Assignment assignment)
    {
        // Mọi khóa ngoại tới assignments là Restrict nên xóa con trước: câu hỏi, rồi dữ liệu thông báo/nhắc hạn
        // (của module thông báo) để worker không nhắc hạn cho bài đã xóa.
        await using var transaction = await _db.Database.BeginTransactionAsync();
        var id = assignment.AssignmentId;
        var eventIds = await _db.AssignmentNotificationEvents.Where(e => e.AssignmentId == id).Select(e => e.EventId).ToListAsync();

        _db.StudentNotifications.RemoveRange(await _db.StudentNotifications.Where(n => n.AssignmentId == id).ToListAsync());
        _db.AssignmentDeadlineReminders.RemoveRange(await _db.AssignmentDeadlineReminders
            .Where(r => r.AssignmentId == id || eventIds.Contains(r.SourceEventId)).ToListAsync());
        _db.AssignmentNotificationRecipients.RemoveRange(await _db.AssignmentNotificationRecipients
            .Where(r => eventIds.Contains(r.EventId)).ToListAsync());
        await _db.SaveChangesAsync();

        _db.AssignmentNotificationEvents.RemoveRange(await _db.AssignmentNotificationEvents.Where(e => e.AssignmentId == id).ToListAsync());
        _db.Questions.RemoveRange(await _db.Questions.Where(q => q.AssignmentId == id).ToListAsync());
        await _db.SaveChangesAsync();

        _db.Assignments.Remove(assignment);
        await _db.SaveChangesAsync();
        await transaction.CommitAsync();
    }

    public Task SaveChangesAsync() => _db.SaveChangesAsync();

    public Task<bool> IsActiveStudentAsync(int studentId, int classId) =>
        _db.ActiveStudentEnrollments().AnyAsync(e => e.UserId == studentId && e.ClassId == classId);
}
