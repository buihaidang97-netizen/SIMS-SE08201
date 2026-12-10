using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Tests.Unit.Classes;

/// <summary>Service đổi lịch giả trả kết quả cố định để test ClassController không cần tầng dưới.</summary>
internal sealed class FakeClassSessionService : IClassSessionService
{
    public ClassSessionEditDto? Session { get; set; }
    public ClassOperationResult NextResult { get; set; } = new(ClassResult.Success, ClassId: 7);

    public int WriteCalls { get; private set; }
    public RescheduleRequest? LastReschedule { get; private set; }
    public int? LastActor { get; private set; }

    public Task<ClassSessionEditDto?> GetSessionAsync(int sessionId) => Task.FromResult(Session?.SessionId == sessionId ? Session : null);

    public Task<ClassOperationResult> RescheduleAsync(int actorUserId, RescheduleRequest request)
    {
        WriteCalls++;
        LastActor = actorUserId;
        LastReschedule = request;
        return Task.FromResult(NextResult);
    }
}
