using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Services;

namespace SIMS.Tests.Unit;

public sealed class DeadlineReminderWorkerTests
{
    [Fact]
    public async Task TransientFailure_UsesNewScopeForRetry_AndStopsCleanly()
    {
        var attempts = 0;
        var recovered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var disposed = new ConcurrentBag<Guid>();
        var scopes = new ConcurrentBag<Guid>();
        var services = new ServiceCollection();
        services.AddScoped<IDeadlineReminderService>(_ => new AttemptService(scopes, disposed, () =>
        {
            if (Interlocked.Increment(ref attempts) == 1) throw new InvalidOperationException("Temporary storage failure");
            recovered.TrySetResult();
            return new DeadlineReminderCycleResult();
        }));
        await using var provider = services.BuildServiceProvider();
        using var worker = new DeadlineReminderWorker(provider.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System,
            Options.Create(new DeadlineReminderOptions { PollInterval = TimeSpan.FromMilliseconds(5) }),
            NullLogger<DeadlineReminderWorker>.Instance);
        await worker.StartAsync(CancellationToken.None);
        await recovered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        await worker.StopAsync(timeout.Token);
        Assert.True(attempts >= 2);
        Assert.Equal(scopes.Count, scopes.Distinct().Count());
        Assert.Equal(scopes.Order(), disposed.Order());
        await worker.ExecuteTask!;
    }

    private sealed class AttemptService : IDeadlineReminderService, IDisposable
    {
        private readonly Guid _id = Guid.NewGuid();
        private readonly ConcurrentBag<Guid> _disposed;
        private readonly Func<DeadlineReminderCycleResult> _attempt;
        public AttemptService(ConcurrentBag<Guid> scopes, ConcurrentBag<Guid> disposed, Func<DeadlineReminderCycleResult> attempt)
        {
            scopes.Add(_id);
            _disposed = disposed;
            _attempt = attempt;
        }
        public Task<DeadlineReminderCycleResult> RunOnceAsync(CancellationToken cancellationToken = default) => Task.FromResult(_attempt());
        public void Dispose() => _disposed.Add(_id);
    }
}
