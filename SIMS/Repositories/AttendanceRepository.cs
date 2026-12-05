using System.Data;
using System.Data.Common;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SIMS.Exceptions;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

public sealed class AttendanceRepository : IAttendanceRepository
{
    private readonly SimsDbContext _dbContext;
    private readonly ILogger<AttendanceRepository> _logger;

    public AttendanceRepository(SimsDbContext dbContext, ILogger<AttendanceRepository> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public Task<string?> GetUserRoleAsync(int userId, CancellationToken cancellationToken = default)
        => ExecuteAsync(() => _dbContext.Users.AsNoTracking().Where(user => user.UserId == userId)
            .Select(user => user.Role).SingleOrDefaultAsync(cancellationToken));

    private IQueryable<AttendanceClassDto> Classes(int? classRoomId = null, int? teacherId = null) =>
        from room in _dbContext.ClassRooms.AsNoTracking()
        join subject in _dbContext.Subjects.AsNoTracking() on room.SubjectId equals subject.SubjectId
        where (classRoomId == null || room.ClassId == classRoomId) && (teacherId == null || room.TeacherId == teacherId)
        orderby room.Code
        select new AttendanceClassDto(room.ClassId, room.Code, room.TeacherId ?? 0, subject.Name);

    public Task<IReadOnlyList<AttendanceClassDto>> GetClassesAsync(int teacherId, CancellationToken cancellationToken = default)
        => ExecuteAsync<IReadOnlyList<AttendanceClassDto>>(async () => await Classes(teacherId: teacherId).ToListAsync(cancellationToken));

    public Task<AttendanceClassDto?> GetClassAsync(int classRoomId, CancellationToken cancellationToken = default)
        => ExecuteAsync(() => Classes(classRoomId: classRoomId).SingleOrDefaultAsync(cancellationToken));

    private IQueryable<AttendanceSessionDto> Sessions(int? classRoomId = null, int? classSessionId = null) => _dbContext.ClassSessions.AsNoTracking()
        .Where(session => (classRoomId == null || session.ClassId == classRoomId) && (classSessionId == null || session.SessionId == classSessionId))
        .OrderBy(session => session.Date).ThenBy(session => session.SessionId)
        .Select(session => new AttendanceSessionDto(session.SessionId, session.ClassId,
            DateOnly.FromDateTime(session.Date), session.Topic,
            _dbContext.Attendances.Count(mark => mark.ClassSessionId == session.SessionId && mark.Status == "P"),
            _dbContext.Attendances.Count(mark => mark.ClassSessionId == session.SessionId && mark.Status == "A"),
            _dbContext.Attendances.Count(mark => mark.ClassSessionId == session.SessionId && mark.Status == "L"),
            session.SlotNumber, session.StartTime, session.EndTime, session.Room));

    public Task<IReadOnlyList<AttendanceSessionDto>> GetSessionsAsync(int classRoomId, CancellationToken cancellationToken = default)
        => ExecuteAsync<IReadOnlyList<AttendanceSessionDto>>(async () => await Sessions(classRoomId: classRoomId).ToListAsync(cancellationToken));

    public Task<AttendanceSessionDto?> GetSessionAsync(int classSessionId, CancellationToken cancellationToken = default)
        => ExecuteAsync(() => Sessions(classSessionId: classSessionId).SingleOrDefaultAsync(cancellationToken));

    public Task<IReadOnlyList<AttendanceEnrollmentDto>> GetEnrollmentsAsync(int classRoomId, CancellationToken cancellationToken = default)
        => ExecuteAsync<IReadOnlyList<AttendanceEnrollmentDto>>(async () =>
        {
            var rows = await (from enrollment in _dbContext.Enrollments.AsNoTracking()
                              join user in _dbContext.Users.AsNoTracking() on enrollment.UserId equals user.UserId
                              where enrollment.ClassId == classRoomId
                              select new { enrollment.ClassId, enrollment.Status, user.UserId, user.StudentCode, user.FullName, user.Role })
                .ToListAsync(cancellationToken);
            // So sánh ordinal trong .NET để không nhận "active" theo collation SQL không phân biệt hoa/thường.
            return rows.Select(row => new AttendanceEnrollmentDto(row.ClassId, row.UserId, row.StudentCode,
                row.FullName, row.Role, row.Status == "Active")).ToArray();
        });

    public Task<IReadOnlyList<AttendanceMarkDto>> GetMarksAsync(int classSessionId, CancellationToken cancellationToken = default)
        => ExecuteAsync<IReadOnlyList<AttendanceMarkDto>>(async () => await _dbContext.Attendances.AsNoTracking()
            .Where(mark => mark.ClassSessionId == classSessionId)
            .Select(mark => new AttendanceMarkDto(mark.UserId, mark.Status, mark.Note)).ToListAsync(cancellationToken));

    public Task<IAttendanceTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction != null)
            throw new InvalidOperationException("Không cho phép giao dịch điểm danh lồng nhau.");

        return ExecuteAsync<IAttendanceTransaction>(async () =>
        {
            // Giữ khóa đọc quyền/lớp/ghi danh đến commit; tránh dữ liệu đổi giữa kiểm tra và ghi.
            var transaction = await _dbContext.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
            return new AttendanceTransaction(_dbContext, transaction, _logger);
        });
    }

    public async Task UpsertAsync(int classSessionId, IReadOnlyList<AttendanceMarkDto> marks, CancellationToken cancellationToken = default)
    {
        if (_dbContext.Database.CurrentTransaction == null)
            throw new InvalidOperationException("Phải mở giao dịch trước khi lưu điểm danh.");

        await ExecuteAsync(async () =>
        {
            var existing = await _dbContext.Attendances.Where(mark => mark.ClassSessionId == classSessionId)
                .ToDictionaryAsync(mark => mark.UserId, cancellationToken);
            foreach (var mark in marks)
            {
                if (existing.TryGetValue(mark.StudentId, out var entity))
                {
                    entity.Status = mark.Status;
                    entity.Note = mark.Note;
                }
                else
                    _dbContext.Attendances.Add(new Attendance
                    {
                        ClassSessionId = classSessionId,
                        UserId = mark.StudentId,
                        Status = mark.Status,
                        Note = mark.Note
                    });
            }
            return await _dbContext.SaveChangesAsync(cancellationToken);
        });
    }

    private async Task<T> ExecuteAsync<T>(Func<Task<T>> operation)
    {
        try
        {
            return await operation();
        }
        catch (Exception exception) when (exception is DbException or DbUpdateException
            || exception is InvalidOperationException && FindSqlException(exception) != null)
        {
            _logger.LogWarning(exception, "Thao tác database điểm danh thất bại.");
            throw TranslateException(exception);
        }
    }

    internal static AttendanceRepositoryException TranslateException(Exception exception)
    {
        var sql = FindSqlException(exception);
        var conflict = sql?.Number is 2601 or 2627 or 547 or 1205 or 1222 or 3960;
        return new AttendanceRepositoryException("Không thể thực hiện thao tác database điểm danh.", conflict, exception);
    }

    private static SqlException? FindSqlException(Exception exception)
    {
        // SQL execution strategy có thể bọc deadlock bằng InvalidOperationException -> DbUpdateException.
        // Chỉ mở các wrapper lưu trữ đã biết, không nuốt lỗi lập trình hoặc OperationCanceledException.
        for (Exception? current = exception; current != null; current = current.InnerException)
        {
            if (current is SqlException sql) return sql;
            if (current is not (InvalidOperationException or DbUpdateException)) return null;
        }
        return null;
    }
}
