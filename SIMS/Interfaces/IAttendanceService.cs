using SIMS.Models;

namespace SIMS.Interfaces;

// actorUserId chỉ lấy từ tài khoản đã xác thực phía server, không nhận TeacherId từ form.
public interface IAttendanceService
{
    Task<AttendanceResult<IReadOnlyList<AttendanceClassDto>>> GetClassesAsync(int actorUserId, CancellationToken cancellationToken = default);
    Task<AttendanceResult<IReadOnlyList<AttendanceSessionDto>>> GetSessionsAsync(int actorUserId, int classRoomId, CancellationToken cancellationToken = default);
    Task<AttendanceResult<AttendanceSheetDto>> GetSheetAsync(int actorUserId, int classRoomId, int classSessionId, CancellationToken cancellationToken = default);

    // Data khi thành công là số sinh viên đã xử lý, không phải số bản ghi mới.
    Task<AttendanceResult<int>> SaveAsync(int actorUserId, SaveAttendanceRequest? request, CancellationToken cancellationToken = default);
}
