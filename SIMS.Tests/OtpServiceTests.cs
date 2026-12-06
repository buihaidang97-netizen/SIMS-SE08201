using Microsoft.AspNetCore.Http;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.Services;
using Xunit;

namespace SIMS.Tests;

public class OtpServiceTests
{
    private readonly InMemorySession _session = new();
    private readonly FakeEmailSender _email = new();
    private readonly OtpService _service;

    public OtpServiceTests()
    {
        var context = new DefaultHttpContext { Session = _session };
        var accessor = new HttpContextAccessor { HttpContext = context };
        _service = new OtpService(accessor, _email);
    }

    [Fact]
    public async Task IssueAndVerify_ValidCode_ReturnsOk()
    {
        await _service.IssueAsync(new PendingOtp { Purpose = "register", Email = "sv@sims.edu" });
        var pending = _service.GetCurrent();

        Assert.NotNull(pending);
        Assert.Equal(6, pending!.Code.Length);
        Assert.Equal("sv@sims.edu", _email.LastTo);

        var result = _service.Verify(pending.Code);
        Assert.Equal(OtpStatus.Ok, result.Status);
    }

    [Fact]
    public async Task Verify_WrongCode_DecrementsRemainingAndLocksAtFive()
    {
        await _service.IssueAsync(new PendingOtp { Purpose = "register", Email = "sv@sims.edu" });

        for (int i = 1; i <= 4; i++)
        {
            var r = _service.Verify("000000");
            if (r.Status == OtpStatus.Ok) return;
            Assert.Equal(OtpStatus.Invalid, r.Status);
            Assert.Equal(5 - i, r.RemainingAttempts);
        }

        var finalResult = _service.Verify("000000");
        Assert.Equal(OtpStatus.TooManyAttempts, finalResult.Status);
        Assert.Null(_service.GetCurrent());
    }

    [Fact]
    public void Verify_WithoutPendingSession_ReturnsMissing()
    {
        var result = _service.Verify("123456");
        Assert.Equal(OtpStatus.Missing, result.Status);
    }

    [Fact]
    public async Task GetResendCooldownSeconds_RightAfterIssue_IsPositive()
    {
        await _service.IssueAsync(new PendingOtp { Purpose = "register", Email = "sv@sims.edu" });
        var pending = _service.GetCurrent()!;

        Assert.True(_service.GetResendCooldownSeconds(pending) > 0);
    }

    private sealed class FakeEmailSender : IEmailSender
    {
        public bool IsConfigured => false;
        public string? LastTo { get; private set; }

        public Task<bool> SendAsync(string to, string subject, string htmlBody)
        {
            LastTo = to;
            return Task.FromResult(false);
        }
    }

    private sealed class InMemorySession : ISession
    {
        private readonly Dictionary<string, byte[]> _store = new();
        public bool IsAvailable => true;
        public string Id { get; } = Guid.NewGuid().ToString("N");
        public IEnumerable<string> Keys => _store.Keys;
        public void Clear() => _store.Clear();
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Remove(string key) => _store.Remove(key);
        public void Set(string key, byte[] value) => _store[key] = value;
        public bool TryGetValue(string key, out byte[] value) => _store.TryGetValue(key, out value!);
    }
}

