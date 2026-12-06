namespace SIMS.Patterns.Observer;

public interface IAssignmentNotificationSink
{
    /// <summary>
    /// Xử lý thông báo theo IdempotencyKey: thử lại cùng nội dung không tạo bản trùng.
    /// Sink thực cần bảo đảm kiểm tra/lưu khóa và hiệu ứng gửi theo cơ chế phù hợp.
    /// </summary>
    Task DeliverAsync(AssignmentNotification notification, CancellationToken cancellationToken = default);
}
