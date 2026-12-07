using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Tests.Unit.TeacherClasses;

/// <summary>Thay IAttendanceService của Ngọc: trả phiếu cố định, ghi lại yêu cầu lưu để kiểm tra dữ liệu gửi đi.</summary>
internal sealed class FakeAttendanceService : IAttendanceService
{
    public List<AttendanceStudentDto> SheetStudents { get; set; } = [];
    public AttendanceResult<AttendanceSheetDto>? SheetFailure { get; set; }
    public AttendanceResult<int>? SaveFailure { get; set; }

    public int SaveCalls { get; private set; }
    public SaveAttendanceRequest? LastSave { get; private set; }
    public (int Actor, int ClassId, int SessionId)? LastSheet { get; private set; }

    public Task<AttendanceResult<IReadOnlyList<AttendanceClassDto>>> GetClassesAsync(int actorUserId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<AttendanceResult<IReadOnlyList<AttendanceSessionDto>>> GetSessionsAsync(int actorUserId, int classRoomId, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException();

    public Task<AttendanceResult<AttendanceSheetDto>> GetSheetAsync(int actorUserId, int classRoomId, int classSessionId, CancellationToken cancellationToken = default)
    {
        LastSheet = (actorUserId, classRoomId, classSessionId);
        return Task.FromResult(SheetFailure ?? AttendanceResult<AttendanceSheetDto>.Success(new(
            new AttendanceClassDto(classRoomId, "SE1801", actorUserId, "Web"),
            new AttendanceSessionDto(classSessionId, classRoomId, new DateOnly(2026, 12, 7)),
            SheetStudents)));
    }

    public Task<AttendanceResult<int>> SaveAsync(int actorUserId, SaveAttendanceRequest? request, CancellationToken cancellationToken = default)
    {
        SaveCalls++;
        LastSave = request;
        return Task.FromResult(SaveFailure ?? AttendanceResult<int>.Success(request!.Students!.Count));
    }
}
