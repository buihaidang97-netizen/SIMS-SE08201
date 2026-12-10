using SIMS.Models;

namespace SIMS.Interfaces;

/// <summary>Đổi lịch từng buổi học của lớp (tách khỏi IClassService để mỗi interface chỉ lo một việc).</summary>
public interface IClassSessionService
{
    Task<ClassSessionEditDto?> GetSessionAsync(int sessionId);
    Task<ClassOperationResult> RescheduleAsync(int actorUserId, RescheduleRequest request);
}
