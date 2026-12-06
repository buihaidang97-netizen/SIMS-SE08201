using SIMS.Interfaces;
using SIMS.Patterns.Observer;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

// Sink scoped: lưu thông báo trong ứng dụng, không gửi email/push và không tự tạo bài tập.
public sealed class SqlAssignmentNotificationSink : IAssignmentNotificationSink
{
    private readonly IStudentNotificationRepository _repository;
    private readonly TimeProvider _timeProvider;

    public SqlAssignmentNotificationSink(IStudentNotificationRepository repository, TimeProvider timeProvider)
    {
        _repository = repository;
        _timeProvider = timeProvider;
    }

    public async Task DeliverAsync(AssignmentNotification notification, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(notification);
        cancellationToken.ThrowIfCancellationRequested();
        if (notification.EventId == Guid.Empty || notification.AssignmentId <= 0 || notification.ClassRoomId <= 0 || notification.StudentId <= 0)
            throw new ArgumentException("Thông báo phải có sự kiện, bài tập, lớp và người nhận hợp lệ.", nameof(notification));
        if (!Enum.IsDefined(notification.Kind) || notification.Kind == AssignmentNotificationKind.ManualAnnouncement || string.IsNullOrWhiteSpace(notification.Title) || notification.Title.Length > 500)
            throw new ArgumentException("Loại thông báo không hợp lệ hoặc tiêu đề vượt 500 ký tự.", nameof(notification));

        var existing = await _repository.FindDeliveryAsync(notification.EventId, notification.Kind, notification.StudentId, cancellationToken);
        if (existing != null)
        {
            EnsureSameContent(existing, notification);
            return;
        }

        var context = await _repository.GetDeliveryContextAsync(notification.AssignmentId, notification.ClassRoomId, notification.StudentId, cancellationToken);
        if (!context.AssignmentMatchesClass || context.UserRole != Roles.Student || context.EnrollmentStatus != "Active")
            throw new InvalidOperationException("Bài tập phải thuộc lớp và người nhận phải là sinh viên ghi danh Active.");

        var stored = await _repository.InsertOrGetAsync(notification, _timeProvider.GetUtcNow(), cancellationToken);
        EnsureSameContent(stored, notification);
    }

    private static void EnsureSameContent(AssignmentNotification existing, AssignmentNotification incoming)
    {
        if (existing != incoming)
            throw new InvalidOperationException("Khóa thông báo đã được dùng với nội dung khác.");
    }
}
