using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Tests.Fakes;

internal sealed class AttendanceServiceStub : IAttendanceService
{
    private readonly IAttendanceService _inner;

    public AttendanceServiceStub(IAttendanceService inner)
    {
        _inner = inner;
    }

    public AttendanceResult<int>? SaveResult { get; set; }

    public Task<AttendanceResult<IReadOnlyList<AttendanceClassDto>>> GetClassesAsync(int actorUserId, CancellationToken cancellationToken = default)
        => _inner.GetClassesAsync(actorUserId, cancellationToken);

    public Task<AttendanceResult<IReadOnlyList<AttendanceSessionDto>>> GetSessionsAsync(int actorUserId, int classRoomId, CancellationToken cancellationToken = default)
        => _inner.GetSessionsAsync(actorUserId, classRoomId, cancellationToken);

    public Task<AttendanceResult<AttendanceSheetDto>> GetSheetAsync(int actorUserId, int classRoomId, int classSessionId, CancellationToken cancellationToken = default)
        => _inner.GetSheetAsync(actorUserId, classRoomId, classSessionId, cancellationToken);

    public Task<AttendanceResult<int>> SaveAsync(int actorUserId, SaveAttendanceRequest? request, CancellationToken cancellationToken = default)
        => SaveResult == null ? _inner.SaveAsync(actorUserId, request, cancellationToken) : Task.FromResult(SaveResult);
}
