using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

// ============================================================================
// [REPOSITORY BÁO CÁO]  - các truy vấn LINQ (EF Core) lấy dữ liệu cho 4 tab báo cáo.
//   - GetOptionsAsync        : dữ liệu dropdown lọc (ngành, môn, lớp, giảng viên)
//   - GetGradeRowsAsync      : tab ĐIỂM SỐ (bài đã chấm, lọc theo ngày chấm)
//   - GetAttendanceRowsAsync : tab CHUYÊN CẦN (lọc theo ngày buổi học)
//   - GetCourseRowsAsync     : tab KHÓA HỌC theo ngành (số môn/lớp/SV + điểm TB thang 10)
//   - GetUserRowsAsync       : tab NGƯỜI DÙNG (lọc theo ngày tạo)
//   - ScopedClasses          : PHÂN QUYỀN DỮ LIỆU - GV chỉ thấy lớp mình
// ============================================================================
public class ReportRepository : IReportRepository
{
    private readonly SimsDbContext _db;

    public ReportRepository(SimsDbContext db)
    {
        _db = db;
    }

    // ---------------- DROPDOWN BỘ LỌC ----------------
    public async Task<ReportOptionsDto> GetOptionsAsync(int? teacherId)
    {
        // Lớp trong phạm vi (GV chỉ lớp mình).
        var classes = _db.ClassRooms.AsNoTracking().Where(c => teacherId == null || c.TeacherId == teacherId);

        var majors = await _db.Majors.AsNoTracking().OrderBy(m => m.Code)
            .Select(m => new ReportOptionItem(m.MajorId, m.Code + " — " + m.Name)).ToListAsync();
        // GV: chỉ các môn có lớp do mình dạy.
        var subjects = await _db.Subjects.AsNoTracking()
            .Where(s => teacherId == null || classes.Any(c => c.SubjectId == s.SubjectId))
            .OrderBy(s => s.Code)
            .Select(s => new ReportOptionItem(s.SubjectId, s.Code + " — " + s.Name)).ToListAsync();
        var classOptions = await classes.OrderBy(c => c.Code)
            .Select(c => new ReportOptionItem(c.ClassId, c.Code)).ToListAsync();
        // Dropdown giảng viên chỉ có cho Admin (GV thì danh sách rỗng).
        var teachers = teacherId != null
            ? new List<ReportOptionItem>()
            : await _db.Users.AsNoTracking().Where(u => u.Role == Roles.Teacher).OrderBy(u => u.FullName)
                .Select(u => new ReportOptionItem(u.UserId, u.FullName)).ToListAsync();

        return new ReportOptionsDto(majors, subjects, classOptions, teachers);
    }

    // ---------------- TAB ĐIỂM SỐ ----------------
    public Task<List<GradeReportRow>> GetGradeRowsAsync(ReportFilter filter, int? teacherId)
    {
        // "Đến ngày" cộng thêm 1 ngày rồi dùng "<" -> lấy trọn ngày cuối (đến 23:59:59).
        var fromDate = filter.From?.Date;
        var toDate = filter.To?.Date.AddDays(1);
        // JOIN submissions - assignments - lớp (đã lọc phạm vi) - subjects - users.
        return (from submission in _db.Submissions.AsNoTracking()
                join assignment in _db.Assignments.AsNoTracking() on submission.AssignmentId equals assignment.AssignmentId
                join room in ScopedClasses(filter, teacherId) on assignment.ClassId equals room.ClassId
                join subject in _db.Subjects.AsNoTracking() on room.SubjectId equals subject.SubjectId
                join user in _db.Users.AsNoTracking() on submission.UserId equals user.UserId
                // Chỉ lấy bài ĐÃ CHẤM; lọc ngành; lọc theo ngày chấm (chưa có thì dùng ngày nộp).
                where submission.Score != null
                      && (filter.MajorId == null || subject.MajorId == filter.MajorId)
                      && (fromDate == null || (submission.GradedAt ?? submission.SubmittedAt) >= fromDate)
                      && (toDate == null || (submission.GradedAt ?? submission.SubmittedAt) < toDate)
                orderby submission.GradedAt descending, user.FullName
                select new GradeReportRow(user.FullName, user.StudentCode, assignment.Title, subject.Name, room.Code,
                    submission.Score!.Value, assignment.MaxScore, submission.GradedAt))
            .ToListAsync();
    }

    // ---------------- TAB CHUYÊN CẦN ----------------
    public Task<List<AttendanceReportRow>> GetAttendanceRowsAsync(ReportFilter filter, int? teacherId)
    {
        var fromDate = filter.From?.Date;
        var toDate = filter.To?.Date.AddDays(1);
        // JOIN attendances - class_sessions - lớp (phạm vi) - subjects - users.
        return (from attendance in _db.Attendances.AsNoTracking()
                join session in _db.ClassSessions.AsNoTracking() on attendance.ClassSessionId equals session.SessionId
                join room in ScopedClasses(filter, teacherId) on session.ClassId equals room.ClassId
                join subject in _db.Subjects.AsNoTracking() on room.SubjectId equals subject.SubjectId
                join user in _db.Users.AsNoTracking() on attendance.UserId equals user.UserId
                where (filter.MajorId == null || subject.MajorId == filter.MajorId)
                      && (fromDate == null || session.Date >= fromDate)
                      && (toDate == null || session.Date < toDate)
                orderby session.Date descending, room.Code, user.FullName
                select new AttendanceReportRow(user.FullName, user.StudentCode, subject.Name, room.Code, attendance.Status, session.Date))
            .ToListAsync();
    }

    // ---------------- TAB KHÓA HỌC THEO NGÀNH (Admin) ----------------
    public async Task<List<CourseReportRow>> GetCourseRowsAsync(ReportFilter filter)
    {
        // Mỗi ngành: đếm số môn, số lớp, số SV (subquery Count -> EF dịch thành SQL).
        var majors = await _db.Majors.AsNoTracking()
            .Where(m => filter.MajorId == null || m.MajorId == filter.MajorId)
            .OrderBy(m => m.Code)
            .Select(m => new
            {
                m.MajorId,
                m.Code,
                m.Name,
                Subjects = _db.Subjects.Count(s => s.MajorId == m.MajorId),
                Classes = _db.ClassRooms.Count(c => _db.Subjects.Any(s => s.SubjectId == c.SubjectId && s.MajorId == m.MajorId)),
                Students = _db.Users.Count(u => u.Role == Roles.Student && u.MajorId == m.MajorId)
            })
            .ToListAsync();

        // Điểm trung bình quy về thang 10 theo ngành của môn; tính phía .NET vì chia theo thang từng bài.
        var scores = await (from submission in _db.Submissions.AsNoTracking()
                            join assignment in _db.Assignments.AsNoTracking() on submission.AssignmentId equals assignment.AssignmentId
                            join room in _db.ClassRooms.AsNoTracking() on assignment.ClassId equals room.ClassId
                            join subject in _db.Subjects.AsNoTracking() on room.SubjectId equals subject.SubjectId
                            where submission.Score != null && assignment.MaxScore > 0
                            select new { subject.MajorId, Score = submission.Score!.Value, assignment.MaxScore })
            .ToListAsync();
        // Nhóm theo ngành -> TB của (điểm × 10 / thang điểm).
        var averages = scores.GroupBy(s => s.MajorId)
            .ToDictionary(g => g.Key, g => g.Average(s => s.Score * 10 / s.MaxScore));

        // Ghép số liệu + điểm TB (ngành chưa có điểm -> null, hiển thị "—").
        return majors.Select(m => new CourseReportRow(m.Code, m.Name, m.Subjects, m.Classes, m.Students,
            averages.TryGetValue(m.MajorId, out var average) ? average : null)).ToList();
    }

    // ---------------- TAB NGƯỜI DÙNG (Admin) ----------------
    public Task<List<UserReportRow>> GetUserRowsAsync(ReportFilter filter)
    {
        var fromDate = filter.From?.Date;
        var toDate = filter.To?.Date.AddDays(1);
        // Lọc theo ngành + ngày tạo tài khoản; sắp theo vai trò rồi họ tên.
        return _db.Users.AsNoTracking()
            .Where(u => (filter.MajorId == null || u.MajorId == filter.MajorId)
                        && (fromDate == null || u.CreatedAt >= fromDate)
                        && (toDate == null || u.CreatedAt < toDate))
            .OrderBy(u => u.Role).ThenBy(u => u.FullName)
            .Select(u => new UserReportRow(u.StudentCode, u.FullName, u.Email, u.Role, u.Status, u.CreatedAt))
            .ToListAsync();
    }

    // PHÂN QUYỀN DỮ LIỆU BÁO CÁO: teacherId != null (GV đăng nhập) -> chỉ lớp của GV đó;
    // kèm bộ lọc giảng viên (Admin chọn) / lớp / môn.
    /// <summary>Lớp trong phạm vi: giảng viên chỉ thấy lớp mình; lọc thêm theo môn/lớp/giảng viên nếu có.</summary>
    private IQueryable<ClassRoom> ScopedClasses(ReportFilter filter, int? teacherId) =>
        _db.ClassRooms.AsNoTracking().Where(c =>
            (teacherId == null || c.TeacherId == teacherId)
            && (filter.TeacherId == null || c.TeacherId == filter.TeacherId)
            && (filter.ClassId == null || c.ClassId == filter.ClassId)
            && (filter.SubjectId == null || c.SubjectId == filter.SubjectId));
}
