using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Tests.Unit.Enrollments;

/// <summary>Service giả trả kết quả cố định để test controller không cần tầng dưới.</summary>
internal sealed class FakeEnrollmentService : IEnrollmentService
{
    public EnrollPanelDto? Panel { get; set; } = new(true, null, 1, [new(1, "SE")], 0, []);
    public EnrollBatchResult NextBatch { get; set; } = new(EnrollmentResult.Success, []);
    public EnrollmentResult NextRemove { get; set; } = EnrollmentResult.Success;

    public int EnrollCalls { get; private set; }
    public IReadOnlyCollection<int>? LastUserIds { get; private set; }
    public (int ClassId, string? Search, int? Major)? LastPanel { get; private set; }

    public Task<EnrollPanelDto?> GetPanelAsync(int classId, string? search, int? majorFilter)
    {
        LastPanel = (classId, search, majorFilter);
        return Task.FromResult(Panel);
    }

    public Task<EnrollBatchResult> EnrollAsync(int classId, IReadOnlyCollection<int> userIds)
    {
        EnrollCalls++;
        LastUserIds = userIds;
        return Task.FromResult(NextBatch);
    }

    public Task<EnrollmentResult> RemoveAsync(int classId, int userId) => Task.FromResult(NextRemove);
}
