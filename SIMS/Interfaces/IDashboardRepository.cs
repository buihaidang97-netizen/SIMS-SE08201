using SIMS.Models;

namespace SIMS.Interfaces;

public interface IDashboardRepository
{
    Task<(int TotalUsers, int PendingUsers, int TotalMajors, int TotalSubjects, int TotalClasses)> GetAdminCountsAsync();
    Task<List<DashboardPendingUserItem>> GetPendingUsersAsync(int take);

    Task<List<int>> GetTeacherClassIdsAsync(int teacherId);
    Task<int> CountDistinctStudentsInClassesAsync(List<int> classIds);
    Task<int> CountOpenAssignmentsInClassesAsync(List<int> classIds, DateTime now);

    Task<List<int>> GetStudentClassIdsAsync(int studentId);
    Task<(int PresentOrLate, int Total)> GetStudentAttendanceStatsAsync(int studentId);
    Task<int> CountUnreadNotificationsAsync(int studentId);
    Task<List<DashboardNotificationItem>> GetRecentNotificationsAsync(int studentId, int take);

    Task<List<DashboardSessionItem>> GetUpcomingSessionsAsync(List<int> classIds, DateTime fromDate, int take);
    Task<List<DashboardAssignmentItem>> GetUpcomingAssignmentsAsync(List<int> classIds, int? studentId, DateTime now, int take);

    Task<(int Present, int Late, int Absent)> GetAttendanceBreakdownAsync(List<int>? classIds, int? studentId);
    Task<List<(string Label, double Value)>> GetMajorStudentCountsAsync(int take);
    Task<List<(string Label, double Value)>> GetTeacherClassStudentCountsAsync(List<int> classIds);
    Task<List<(string Label, double Value)>> GetStudentGradedScoresAsync(int studentId, int take);
}

