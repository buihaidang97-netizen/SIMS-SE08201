using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Tests.Fakes.Coursework;

/// <summary>Ghi lại lời gọi thông báo; kèm số bài tập đã lưu tại thời điểm gọi để kiểm tra "gọi sau khi lưu".</summary>
public sealed class FakeAssignmentNotificationService(CourseworkStore store) : IAssignmentNotificationService
{
    public AssignmentNotificationDispatchCode Code { get; set; } = AssignmentNotificationDispatchCode.Success;
    public List<(int Actor, int AssignmentId, bool AlreadySaved)> Calls { get; } = [];

    public Task<AssignmentNotificationDispatchResult> PublishCreatedAsync(int actorUserId, int assignmentId, CancellationToken cancellationToken = default)
    {
        Calls.Add((actorUserId, assignmentId, store.Assignments.Any(a => a.AssignmentId == assignmentId)));
        return Task.FromResult(new AssignmentNotificationDispatchResult(Code, RecipientCount: Code == AssignmentNotificationDispatchCode.Success ? 1 : 0));
    }
}
