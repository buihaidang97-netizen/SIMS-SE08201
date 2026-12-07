using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public class DashboardService : IDashboardService
{
    private readonly IDashboardRepository _repo;

    public DashboardService(IDashboardRepository repo)
    {
        _repo = repo;
    }

    /// <summary>Tổng hợp số liệu tổng quan và danh sách việc cần xem theo đúng vai trò (Admin / Teacher / Student).</summary>
    public Task<DashboardViewModel> GetDashboardAsync(int userId, string role, string displayName) =>
        role switch
        {
            Roles.Admin => BuildAdminAsync(displayName),
            Roles.Teacher => BuildTeacherAsync(userId, displayName),
            _ => BuildStudentAsync(userId, displayName)
        };

    private async Task<DashboardViewModel> BuildAdminAsync(string displayName)
    {
        var counts = await _repo.GetAdminCountsAsync();
        var pending = await _repo.GetPendingUsersAsync(5);
        var majorStats = await _repo.GetMajorStudentCountsAsync(6);
        var att = await _repo.GetAttendanceBreakdownAsync(null, null);

        return new DashboardViewModel
        {
            Role = Roles.Admin,
            DisplayName = displayName,
            PendingUsers = pending,
            Charts = new List<DashboardChartData>
            {
                new("adminMajorChart", "Sinh viên theo chuyên ngành", "Top chuyên ngành có số sinh viên cao nhất", "bar",
                    majorStats.Select(x => x.Label).ToList(),
                    majorStats.Select(x => x.Value).ToList(),
                    new() { "#10b981", "#0ea5a4", "#34d399", "#059669", "#14b8a6", "#6ee7b7" }),
                BuildAttendanceChart("adminAttChart", "Tỷ lệ điểm danh toàn trường", "Phân bố Có mặt / Đi muộn / Vắng", att)
            },
            Kpis = new List<DashboardKpiItem>
            {
                new("Người dùng", counts.TotalUsers.ToString(),
                    counts.PendingUsers > 0 ? $"{counts.PendingUsers} tài khoản chờ xác nhận" : "Tất cả đã kích hoạt",
                    "users", counts.PendingUsers > 0 ? "amber" : "emerald", "/Users"),
                new("Chuyên ngành", counts.TotalMajors.ToString(), "Danh mục ngành đào tạo", "graduation-cap", "emerald", "/Major"),
                new("Môn học", counts.TotalSubjects.ToString(), "Học phần trong chương trình", "book-open", "sky", "/Subject"),
                new("Lớp học", counts.TotalClasses.ToString(), "Lớp đang quản lý", "school", "violet", "/Class")
            }
        };
    }

    private async Task<DashboardViewModel> BuildTeacherAsync(int teacherId, string displayName)
    {
        var now = DateTime.Now;
        var classIds = await _repo.GetTeacherClassIdsAsync(teacherId);
        var studentCount = await _repo.CountDistinctStudentsInClassesAsync(classIds);
        var openAssignments = await _repo.CountOpenAssignmentsInClassesAsync(classIds, now);
        var sessions = await _repo.GetUpcomingSessionsAsync(classIds, now.Date, 5);
        var assignments = await _repo.GetUpcomingAssignmentsAsync(classIds, null, now, 5);
        var classStats = await _repo.GetTeacherClassStudentCountsAsync(classIds);
        var att = await _repo.GetAttendanceBreakdownAsync(classIds, null);

        return new DashboardViewModel
        {
            Role = Roles.Teacher,
            DisplayName = displayName,
            UpcomingSessions = sessions,
            UpcomingAssignments = assignments,
            Charts = new List<DashboardChartData>
            {
                new("teacherClassChart", "Sĩ số theo lớp phụ trách", "Số sinh viên đang hoạt động mỗi lớp", "bar",
                    classStats.Select(x => x.Label).ToList(),
                    classStats.Select(x => x.Value).ToList(),
                    new() { "#10b981", "#0ea5a4", "#34d399", "#059669", "#14b8a6", "#6ee7b7" }),
                BuildAttendanceChart("teacherAttChart", "Chuyên cần các lớp giảng dạy", "Tỷ lệ Có mặt / Đi muộn / Vắng", att)
            },
            Kpis = new List<DashboardKpiItem>
            {
                new("Lớp phụ trách", classIds.Count.ToString(), "Lớp đang giảng dạy", "school", "emerald", "/Attendance"),
                new("Sinh viên", studentCount.ToString(), "Đang theo học các lớp", "users", "sky", "/Attendance"),
                new("Buổi dạy sắp tới", sessions.Count.ToString(), "Từ hôm nay trở đi", "calendar-days", "amber", "/Attendance"),
                new("Bài tập đang mở", openAssignments.ToString(), "Chưa hết hạn nộp", "file-pen-line", "violet", "/Assignment")
            }
        };
    }

    private async Task<DashboardViewModel> BuildStudentAsync(int studentId, string displayName)
    {
        var now = DateTime.Now;
        var classIds = await _repo.GetStudentClassIdsAsync(studentId);
        var (presentOrLate, totalAttendance) = await _repo.GetStudentAttendanceStatsAsync(studentId);
        var unread = await _repo.CountUnreadNotificationsAsync(studentId);
        var sessions = await _repo.GetUpcomingSessionsAsync(classIds, now.Date, 5);
        var assignments = await _repo.GetUpcomingAssignmentsAsync(classIds, studentId, now, 5);
        var notifications = await _repo.GetRecentNotificationsAsync(studentId, 5);
        var scores = await _repo.GetStudentGradedScoresAsync(studentId, 8);
        var att = await _repo.GetAttendanceBreakdownAsync(null, studentId);

        var rateText = totalAttendance > 0
            ? $"{Math.Round(presentOrLate * 100.0 / totalAttendance)}%"
            : "—";
        var rateSub = totalAttendance > 0
            ? $"{presentOrLate}/{totalAttendance} buổi có mặt"
            : "Chưa có dữ liệu điểm danh";

        return new DashboardViewModel
        {
            Role = Roles.Student,
            DisplayName = displayName,
            UpcomingSessions = sessions,
            UpcomingAssignments = assignments,
            RecentNotifications = notifications,
            Charts = new List<DashboardChartData>
            {
                new("studentScoreChart", "Tiến độ điểm số bài tập", "Các bài nộp đã được giảng viên chấm điểm", "line",
                    scores.Select(x => x.Label).ToList(),
                    scores.Select(x => x.Value).ToList(),
                    new() { "#10b981" }),
                BuildAttendanceChart("studentAttChart", "Tỷ lệ chuyên cần cá nhân", "Tổng hợp các buổi đã điểm danh", att)
            },
            Kpis = new List<DashboardKpiItem>
            {
                new("Lớp đang học", classIds.Count.ToString(), "Học kỳ hiện tại", "book-open", "emerald", "/Student/Schedule"),
                new("Chuyên cần", rateText, rateSub, "check-circle-2", "sky", "/Student/Attendance"),
                new("Bài tập sắp hạn", assignments.Count.ToString(), "Cần theo dõi & nộp bài", "clipboard-list", "amber", "/Submission"),
                new("Thông báo mới", unread.ToString(), unread > 0 ? "Chưa đọc trong hộp thư" : "Đã đọc hết", "bell", unread > 0 ? "rose" : "emerald", "/Notifications")
            }
        };
    }

    private static DashboardChartData BuildAttendanceChart(string id, string title, string subtitle, (int Present, int Late, int Absent) att)
    {
        var hasAny = att.Present + att.Late + att.Absent > 0;
        return new DashboardChartData(
            id,
            title,
            subtitle,
            "doughnut",
            hasAny ? new() { "Có mặt", "Đi muộn", "Vắng mặt" } : new(),
            hasAny ? new() { att.Present, att.Late, att.Absent } : new(),
            new() { "#10b981", "#f59e0b", "#f43f5e" });
    }
}

