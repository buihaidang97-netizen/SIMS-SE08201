using SIMS.Models;

namespace SIMS.Interfaces;

public interface IAttendanceRepository
{
    Task<string?> GetUserRoleAsync(int userId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttendanceClassDto>> GetClassesAsync(int teacherId, CancellationToken cancellationToken = default);
    Task<AttendanceClassDto?> GetClassAsync(int classRoomId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttendanceSessionDto>> GetSessionsAsync(int classRoomId, CancellationToken cancellationToken = default);
    Task<AttendanceSessionDto?> GetSessionAsync(int classSessionId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttendanceEnrollmentDto>> GetEnrollmentsAsync(int classRoomId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AttendanceMarkDto>> GetMarksAsync(int classSessionId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Mở phạm vi đọc/ghi nhất quán cho cùng Repository/DbContext, bảo vệ quyền và ghi danh
    /// từ lúc Service kiểm tra đến khi commit. Không cho phép giao dịch lồng nhau.
    /// </summary>
    Task<IAttendanceTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Chỉ dùng trong giao dịch đang mở. Thêm/cập nhật theo cặp buổi/sinh viên,
    /// không commit tại đây và không xóa bản ghi ngoài danh sách. Database cần unique index cho cặp khóa.
    /// </summary>
    Task UpsertAsync(int classSessionId, IReadOnlyList<AttendanceMarkDto> marks, CancellationToken cancellationToken = default);
}
