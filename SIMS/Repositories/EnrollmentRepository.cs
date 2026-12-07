using System.Data;
using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

public class EnrollmentRepository : IEnrollmentRepository
{
    private const string ActiveEnrollment = "Active";
    private readonly SimsDbContext _db;

    public EnrollmentRepository(SimsDbContext db)
    {
        _db = db;
    }

    // Lớp cũ chưa lưu MajorId thì lấy ngành của môn.
    public Task<EnrollmentClassInfo?> GetClassAsync(int classId) =>
        (from c in _db.ClassRooms.AsNoTracking()
         where c.ClassId == classId
         join s in _db.Subjects.AsNoTracking() on c.SubjectId equals s.SubjectId
         select new EnrollmentClassInfo(c.ClassId, c.Code, c.MajorId ?? s.MajorId, c.Capacity, c.StartDate, c.EndDate, c.Status))
        .FirstOrDefaultAsync();

    public Task<int> CountActiveAsync(int classId) =>
        _db.Enrollments.CountAsync(e => e.ClassId == classId && e.Status == ActiveEnrollment);

    public Task<List<int>> GetEnrolledUserIdsAsync(int classId) =>
        _db.Enrollments.Where(e => e.ClassId == classId).Select(e => e.UserId).ToListAsync();

    public Task<List<EnrollmentStudentInfo>> GetStudentsAsync(IReadOnlyCollection<int> userIds) =>
        _db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.UserId))
            .Select(u => new EnrollmentStudentInfo(u.UserId, u.StudentCode, u.FullName, u.Role, u.Status, u.MajorId))
            .ToListAsync();

    public async Task<(int Total, List<AvailableStudentDto> Students)> SearchAvailableAsync(int classId, string? search, int? majorId, int take)
    {
        var query = _db.Users.AsNoTracking()
            .Where(u => u.Role == Roles.Student && u.Status == UserStatuses.Active
                        && !_db.Enrollments.Any(e => e.ClassId == classId && e.UserId == u.UserId));
        if (majorId != null)
            query = query.Where(u => u.MajorId == majorId);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(u => (u.StudentCode != null && u.StudentCode.Contains(term))
                                     || u.FullName.Contains(term) || u.Email.Contains(term));
        }

        var total = await query.CountAsync();
        var students = await (from u in query
                              join m in _db.Majors.AsNoTracking() on u.MajorId equals (int?)m.MajorId into majors
                              from m in majors.DefaultIfEmpty()
                              orderby u.StudentCode, u.FullName
                              select new AvailableStudentDto(u.UserId, u.StudentCode, u.FullName, u.Email, m == null ? null : m.Code))
            .Take(take)
            .ToListAsync();
        return (total, students);
    }

    public Task<List<ClassOptionDto>> GetMajorOptionsAsync() =>
        _db.Majors.AsNoTracking().OrderBy(m => m.Code)
            .Select(m => new ClassOptionDto(m.MajorId, m.Code))
            .ToListAsync();

    public async Task<bool> AddAsync(IReadOnlyList<Enrollment> enrollments)
    {
        _db.Enrollments.AddRange(enrollments);
        try
        {
            await _db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            foreach (var enrollment in enrollments)
                _db.Entry(enrollment).State = EntityState.Detached;
            return false;
        }
    }

    public Task<Enrollment?> FindAsync(int classId, int userId) =>
        _db.Enrollments.FirstOrDefaultAsync(e => e.ClassId == classId && e.UserId == userId);

    public async Task<bool> HasLearningDataAsync(int classId, int userId) =>
        await (from a in _db.Attendances
               join s in _db.ClassSessions on a.ClassSessionId equals s.SessionId
               where s.ClassId == classId && a.UserId == userId
               select a).AnyAsync()
        || await (from sub in _db.Submissions
                  join asg in _db.Assignments on sub.AssignmentId equals asg.AssignmentId
                  where asg.ClassId == classId && sub.UserId == userId
                  select sub).AnyAsync();

    public async Task RemoveAsync(Enrollment enrollment)
    {
        _db.Enrollments.Remove(enrollment);
        await _db.SaveChangesAsync();
    }

    // InMemory không hỗ trợ giao dịch nên chạy thẳng.
    public async Task<T> InTransactionAsync<T>(Func<Task<T>> work)
    {
        if (!_db.Database.IsRelational())
            return await work();

        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var result = await work();
        await transaction.CommitAsync();
        return result;
    }
}
