using SIMS.Interfaces;

namespace SIMS.Services;

/// <summary>
/// Dịch vụ chạy nền định kỳ tự động xóa các tài khoản đăng ký bị từ chối (Rejected) quá 7 ngày
/// để giải phóng dữ liệu và cho phép đăng ký lại.
/// </summary>
public class RejectedUserCleanupService : BackgroundService
{
    public const int RetentionDays = 7;
    private static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger<RejectedUserCleanupService> _logger;

    public RejectedUserCleanupService(IServiceScopeFactory scopes, ILogger<RejectedUserCleanupService> logger)
    {
        _scopes = scopes;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopes.CreateScope();
                var users = scope.ServiceProvider.GetRequiredService<IUserService>();
                var removed = await users.PurgeExpiredRejectedAsync(RetentionDays);
                if (removed > 0)
                    _logger.LogInformation("Đã tự động xóa {Count} tài khoản bị từ chối quá {Days} ngày.", removed, RetentionDays);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Lỗi khi dọn tài khoản bị từ chối quá hạn.");
            }

            try
            {
                await Task.Delay(Interval, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }
}

