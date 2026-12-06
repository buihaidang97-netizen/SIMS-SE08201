using SIMS.Interfaces;

namespace SIMS.Patterns.Observer;

/// <summary>Đối chiếu lịch SQL ngay sau sự kiện đã lưu; worker tiếp tục gửi đúng giờ và phục hồi khi subscriber lỗi.</summary>
public sealed class DeadlineReminderObserver(IServiceScopeFactory scopeFactory) : IAssignmentObserver
{
    public async Task OnAssignmentCreatedAsync(AssignmentCreatedEvent assignment, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(assignment);
        cancellationToken.ThrowIfCancellationRequested();
        // Không dùng DbContext/giao dịch của publisher hoặc StudentNotifier.
        await using var scope = scopeFactory.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IDeadlineReminderService>().RunOnceAsync(cancellationToken);
    }
}
