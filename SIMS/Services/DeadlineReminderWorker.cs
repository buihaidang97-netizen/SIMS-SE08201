using Microsoft.Extensions.Options;
using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Services;

public sealed class DeadlineReminderWorker(IServiceScopeFactory scopeFactory, TimeProvider clock,
    IOptions<DeadlineReminderOptions> options, ILogger<DeadlineReminderWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Mỗi lần thử lại dùng scope/DbContext mới, không giữ tracking từ giao dịch lỗi.
                await using var scope = scopeFactory.CreateAsyncScope();
                var result = await scope.ServiceProvider.GetRequiredService<IDeadlineReminderService>().RunOnceAsync(stoppingToken);
                if (result.SentJobs > 0)
                    logger.LogInformation("Đã xử lý {Jobs} lịch nhắc, tạo {Notifications} thông báo.", result.SentJobs, result.Notifications);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception)
            {
                logger.LogError(exception, "Chưa xử lý được lịch nhắc; sẽ thử lại ở chu kỳ tiếp theo.");
            }

            try { await Task.Delay(options.Value.PollInterval, clock, stoppingToken); }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
        }
    }
}
