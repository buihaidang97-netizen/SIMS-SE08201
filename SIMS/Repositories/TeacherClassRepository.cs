using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

public class TeacherClassRepository : ITeacherClassRepository
{
    // Mã trạng thái điểm danh dùng chung với module của Ngọc (attendances.Status).
    private const string Present = "P", Late = "L", Absent = "A";
    private const string ActiveEnrollment = "Active";
    private readonly SimsDbContext _db;

    public TeacherClassRepository(SimsDbContext db)
    {
        _db = db;
    }

    // SV ghi danh Active có role STUDENT – cùng điều kiện "đủ điều kiện điểm danh" của AttendanceService.
    private IQueryable<int> ActiveStudentIds(int classId) =>
        from e in _db.Enrollments
        where e.ClassId == classId && e.Status == ActiveEnrollment
        join u in _db.Users on e.UserId equals u.UserId
        where u.Role == Roles.Student
        select u.UserId;

    public async Task<List<TeacherClassRow>> GetClassesAsync(int teacherId)
    {
        var heads = await (from c in _db.ClassRooms.AsNoTracking()
                           where c.TeacherId == teacherId
                           join s in _db.Subjects.AsNoTracking() on c.SubjectId equals s.SubjectId
                           join m in _db.Majors.AsNoTracking() on c.MajorId ?? s.MajorId equals m.MajorId into majors
                           from m in majors.DefaultIfEmpty()
                           orderby c.Code
                           select new
                           {
                               c.ClassId, c.Code, MajorId = c.MajorId ?? s.MajorId, MajorCode = m == null ? null : m.Code,
                               SubjectCode = s.Code, SubjectName = s.Name, c.StartDate, c.EndDate, c.Status,
                               Students = _db.Enrollments.Count(e => e.ClassId == c.ClassId && e.Status == ActiveEnrollment
                                   && _db.Users.Any(u => u.UserId == e.UserId && u.Role == Roles.Student))
                           })
            .ToListAsync();

        var classIds = heads.Select(h => h.ClassId).ToList();
        var sessions = (await _db.ClassSessions.AsNoTracking()
                .Where(s => classIds.Contains(s.ClassId))
                .Select(s => new { s.ClassId, s.Date, s.SlotNumber })
                .ToListAsync())
            .ToLookup(s => s.ClassId, s => (s.Date, s.SlotNumber));

        return heads.Select(h => new TeacherClassRow(h.ClassId, h.Code, h.MajorId, h.MajorCode, h.SubjectCode, h.SubjectName,
            h.StartDate, h.EndDate, h.Status, h.Students, sessions[h.ClassId].ToList())).ToList();
    }

    public Task<TeacherClassHeadRow?> GetHeadAsync(int classId) =>
        (from c in _db.ClassRooms.AsNoTracking()
         where c.ClassId == classId
         join s in _db.Subjects.AsNoTracking() on c.SubjectId equals s.SubjectId
         join m in _db.Majors.AsNoTracking() on c.MajorId ?? s.MajorId equals m.MajorId into majors
         from m in majors.DefaultIfEmpty()
         select new TeacherClassHeadRow(c.ClassId, c.Code, c.TeacherId, s.Code, s.Name,
             m == null ? null : m.Code, m == null ? null : m.Name, c.StartDate, c.EndDate, c.Status))
        .FirstOrDefaultAsync();

    public async Task<List<TeacherClassSessionDto>> GetSessionsAsync(int classId)
    {
        var rows = await _db.ClassSessions.AsNoTracking()
            .Where(s => s.ClassId == classId)
            .OrderBy(s => s.Date).ThenBy(s => s.SlotNumber).ThenBy(s => s.SessionId)
            .Select(s => new
            {
                s.SessionId, s.Date, s.SlotNumber, s.StartTime, s.EndTime, s.Room,
                P = _db.Attendances.Count(a => a.ClassSessionId == s.SessionId && a.Status == Present),
                L = _db.Attendances.Count(a => a.ClassSessionId == s.SessionId && a.Status == Late),
                A = _db.Attendances.Count(a => a.ClassSessionId == s.SessionId && a.Status == Absent)
            })
            .ToListAsync();

        return rows.Select((s, i) => new TeacherClassSessionDto(s.SessionId, i + 1, s.Date, s.SlotNumber, s.StartTime, s.EndTime, s.Room, s.P, s.L, s.A))
            .ToList();
    }

    public async Task<List<TeacherClassStudentDto>> GetStudentsAsync(int classId)
    {
        var students = await _db.Users.AsNoTracking()
            .Where(u => ActiveStudentIds(classId).Contains(u.UserId))
            .OrderBy(u => u.FullName).ThenBy(u => u.UserId)
            .Select(u => new { u.UserId, u.StudentCode, u.FullName, u.Email })
            .ToListAsync();

        var counts = (await (from a in _db.Attendances.AsNoTracking()
                             join s in _db.ClassSessions on a.ClassSessionId equals s.SessionId
                             where s.ClassId == classId
                             group a by new { a.UserId, a.Status } into g
                             select new { g.Key.UserId, g.Key.Status, Count = g.Count() })
                .ToListAsync())
            .ToDictionary(c => (c.UserId, c.Status), c => c.Count);

        int Count(int userId, string status) => counts.GetValueOrDefault((userId, status));
        return students.Select(u => new TeacherClassStudentDto(u.UserId, u.StudentCode, u.FullName, u.Email,
            Count(u.UserId, Present), Count(u.UserId, Late), Count(u.UserId, Absent))).ToList();
    }
}
