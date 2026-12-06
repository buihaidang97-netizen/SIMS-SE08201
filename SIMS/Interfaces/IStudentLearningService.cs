using SIMS.Models;

namespace SIMS.Interfaces;

public interface IStudentLearningService
{
    Task<AttendanceResult<StudentAttendanceViewModel>> HistoryAsync(int actor, int? classId, string? search, CancellationToken cancellationToken = default);
    Task<AttendanceResult<StudentScheduleViewModel>> ScheduleAsync(int actor, DateOnly? week, CancellationToken cancellationToken = default);
}
