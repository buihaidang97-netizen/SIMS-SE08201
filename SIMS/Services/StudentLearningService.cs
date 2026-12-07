using System.Data.Common;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public sealed class StudentLearningService(IStudentLearningRepository repository, TimeProvider clock,
    ILogger<StudentLearningService> logger) : IStudentLearningService
{
    /// <summary>Chỉ đọc lịch sử của chính sinh viên, giữ kết quả cũ kể cả khi đã rút lớp.</summary>
    public Task<AttendanceResult<StudentAttendanceViewModel>> HistoryAsync(int actor, int? classId, string? search, CancellationToken cancellationToken = default)
        => ExecuteAsync(actor, async () =>
        {
            var sessions = await repository.GetSessionsAsync(actor, cancellationToken);
            if (classId != null && !sessions.Any(item => item.ClassId == classId))
                return AttendanceResult<StudentAttendanceViewModel>.Failure(AttendanceResultCode.NotFound);
            var query = (search ?? "").Trim();
            if (query.Length > 100) return AttendanceResult<StudentAttendanceViewModel>.Failure(AttendanceResultCode.InvalidRequest);
            var rows = sessions.Where(item => item.Status is "P" or "A" or "L")
                .Where(item => classId == null || item.ClassId == classId)
                .Where(item => query.Length == 0 || $"{item.ClassCode} {item.Subject} {item.Day:dd/MM/yyyy} {item.Note}"
                    .Contains(query, StringComparison.CurrentCultureIgnoreCase)).ToArray();
            return AttendanceResult<StudentAttendanceViewModel>.Success(new()
            { ClassId = classId, Search = query, Rows = rows, Classes = sessions.DistinctBy(item => item.ClassId).OrderBy(item => item.ClassCode).ToArray() });
        }, cancellationToken);

    /// <summary>Lịch tuần lấy từ lớp đang ghi danh và cấu hình ca trong SQL; giữ giờ đã lưu của từng buổi học.</summary>
    public Task<AttendanceResult<StudentScheduleViewModel>> ScheduleAsync(int actor, DateOnly? week, CancellationToken cancellationToken = default)
        => ExecuteAsync(actor, async () =>
        {
            var today = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).DateTime);
            var start = StudentAttendanceViewModel.WeekStart(week ?? today);
            if (start > new DateOnly(9999, 12, 25)) return AttendanceResult<StudentScheduleViewModel>.Failure(AttendanceResultCode.InvalidRequest);
            var sessions = (await repository.GetSessionsAsync(actor, cancellationToken)).Where(item => item.IsEnrolled).ToArray();
            return AttendanceResult<StudentScheduleViewModel>.Success(new()
            {
                Today = today,
                Week = start,
                ConfiguredSlots = await repository.GetSlotsAsync(cancellationToken),
                Rows = sessions.Where(item => item.Day >= start && item.Day <= start.AddDays(6)).ToArray(),
                AvailableWeeks = sessions.Select(item => StudentAttendanceViewModel.WeekStart(item.Day)).Append(start)
                    .Append(StudentAttendanceViewModel.WeekStart(today)).Distinct().OrderByDescending(item => item).ToArray()
            });
        }, cancellationToken);

    private async Task<AttendanceResult<T>> ExecuteAsync<T>(int actor, Func<Task<AttendanceResult<T>>> action, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            if (actor <= 0 || await repository.GetRoleAsync(actor, cancellationToken) != Roles.Student)
                return AttendanceResult<T>.Failure(AttendanceResultCode.Forbidden);
            return await action();
        }
        catch (Exception exception) when (exception is DbException or InvalidOperationException { InnerException: DbException })
        {
            logger.LogWarning(exception, "Không tải được lịch/điểm danh của sinh viên {Actor}.", actor);
            return AttendanceResult<T>.Failure(AttendanceResultCode.DataUnavailable);
        }
    }
}
