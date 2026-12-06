using SIMS.Models;

namespace SIMS.Interfaces;

public interface IAssignmentNotificationService
{
    // Gọi sau khi lưu/commit/dispose bài tập; actor lấy từ tài khoản đã xác thực.
    // Chỉ nhận ID: tiêu đề, hạn nộp và người nhận đều được đọc từ database.
    Task<AssignmentNotificationDispatchResult> PublishCreatedAsync(int actorUserId, int assignmentId, CancellationToken cancellationToken = default);
}
