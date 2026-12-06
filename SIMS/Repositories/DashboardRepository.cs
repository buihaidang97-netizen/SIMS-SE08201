using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

public class DashboardRepository : IDashboardRepository
{
    private readonly SimsDbContext _db;

    public DashboardRepository(SimsDbContext db)
    {
        _db = db;
    }

    public async Task<(int TotalUsers, int PendingUsers, int TotalMajors, int TotalSubjects, int TotalClasses)> GetAdminCountsAsync()
    {
        var totalUsers = await _db.Users.AsNoTracking().CountAsync();
        var pendingUsers = await _db.Users.AsNoTracking().CountAsync(u => u.Status == UserStatuses.Inactive);
        var totalMajors = await _db.Majors.AsNoTracking().CountAsync();
        var totalSubjects = await _db.Subjects.AsNoTracking().CountAsync();
        var totalClasses = await _db.ClassRooms.AsNoTracking().CountAsync();
        return (totalUsers, pendingUsers, totalMajors, totalSubjects, totalClasses);
    }

    public Task<List<DashboardPendingUserItem>> GetPendingUsersAsync(int take) =>
        _db.Users.AsNoTracking()
            .Where(u => u.Status == UserStatuses.Inactive)
            .OrderByDescending(u => u.CreatedAt)
            .Take(take)
            .Select(u => new DashboardPendingUserItem(u.UserId, u.FullName, u.Email, u.StudentCode, u.CreatedAt))
            .ToListAsync();

    public Task<List<int>> GetTeacherClassIdsAsync(int teacherId) =>
        _db.ClassRooms.AsNoTracking()
            .Where(c => c.TeacherId == teacherId)
            .Select(c => c.ClassId)
            .ToListAsync();

    public Task<int> CountDistinctStudentsInClassesAsync(List<int> classIds)
    {
        if (classIds.Count == 0) return Task.FromResult(0);
        return _db.Enrollments.AsNoTracking()
            .Where(e => classIds.Contains(e.ClassId) && e.Status == "Active")
            .Select(e => e.UserId)
            .Distinct()
            .CountAsync();
    }

    public Task<int> CountOpenAssignmentsInClassesAsync(List<int> classIds, DateTime now)
    {
        if (classIds.Count == 0) return Task.FromResult(0);
        return _db.Assignments.AsNoTracking()
            .CountAsync(a => classIds.Contains(a.ClassId) && a.Deadline >= now);
    }

    public Task<List<int>> GetStudentClassIdsAsync(int studentId) =>
        _db.Enrollments.AsNoTracking()
            .Where(e => e.UserId == studentId && e.Status == "Active")
            .Select(e => e.ClassId)
            .Distinct()
            .ToListAsync();

    public async Task<(int PresentOrLate, int Total)> GetStudentAttendanceStatsAsync(int studentId)
    {
        var statuses = await _db.Attendances.AsNoTracking()
            .Where(a => a.UserId == studentId)
            .Select(a => a.Status)
            .ToListAsync();

        var presentOrLate = statuses.Count(s => s == "P" || s == "L");
        return (presentOrLate, statuses.Count);
    }

    public Task<int> CountUnreadNotificationsAsync(int studentId) =>
        _db.StudentNotifications.AsNoTracking()
            .CountAsync(n => n.StudentId == studentId && n.ReadAt == null);

    public Task<List<DashboardNotificationItem>> GetRecentNotificationsAsync(int studentId, int take) =>
        _db.StudentNotifications.AsNoTracking()
            .Where(n => n.StudentId == studentId)
            .OrderByDescending(n => n.CreatedAt)
            .Take(take)
            .Select(n => new DashboardNotificationItem(n.Title, n.DueAt, n.ReadAt != null))
            .ToListAsync();

    public async Task<List<DashboardSessionItem>> GetUpcomingSessionsAsync(List<int> classIds, DateTime fromDate, int take)
    {
        if (classIds.Count == 0) return new List<DashboardSessionItem>();

        var query = from s in _db.ClassSessions.AsNoTracking()
                    join c in _db.ClassRooms.AsNoTracking() on s.ClassId equals c.ClassId
                    join sub in _db.Subjects.AsNoTracking() on c.SubjectId equals sub.SubjectId
                    where classIds.Contains(s.ClassId) && s.Date >= fromDate
                    orderby s.Date, s.SlotNumber
                    select new DashboardSessionItem(s.ClassId, c.Code, sub.Name, s.Date, s.SlotNumber, s.Room, s.Topic);

        return await query.Take(take).ToListAsync();
    }

    public async Task<List<DashboardAssignmentItem>> GetUpcomingAssignmentsAsync(List<int> classIds, int? studentId, DateTime now, int take)
    {
        if (classIds.Count == 0) return new List<DashboardAssignmentItem>();

        var raw = await (from a in _db.Assignments.AsNoTracking()
                         join c in _db.ClassRooms.AsNoTracking() on a.ClassId equals c.ClassId
                         where classIds.Contains(a.ClassId) && a.Deadline >= now
                         orderby a.Deadline
                         select new { a.AssignmentId, a.Title, c.Code, a.Deadline, a.MaxScore })
                        .Take(take)
                        .ToListAsync();

        if (raw.Count == 0) return new List<DashboardAssignmentItem>();

        var subMap = new Dictionary<int, int?>();
        if (studentId.HasValue)
        {
            var ids = raw.Select(r => r.AssignmentId).ToList();
            var subs = await _db.Submissions.AsNoTracking()
                .Where(s => s.UserId == studentId.Value && ids.Contains(s.AssignmentId))
                .Select(s => new { s.AssignmentId, s.Score })
                .ToListAsync();
            foreach (var s in subs)
                subMap[s.AssignmentId] = s.Score;
        }

        return raw.Select(r => new DashboardAssignmentItem(
            r.Title,
            r.Code,
            r.Deadline,
            subMap.ContainsKey(r.AssignmentId),
            subMap.TryGetValue(r.AssignmentId, out var score) ? score : null,
            r.MaxScore)).ToList();
    }
}

