using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace SIMS.Tests.Fakes;

// Chỉ được đăng ký bởi host kiểm thử, không dùng trong ứng dụng SIMS.
internal sealed class AttendanceTestAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public AttendanceTestAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder) : base(options, logger, encoder) { }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var role = Request.Headers["X-Test-Role"].FirstOrDefault() ?? "TEACHER";
        if (role == "ANONYMOUS") return Task.FromResult(AuthenticateResult.NoResult());
        var claims = new List<Claim> { new(ClaimTypes.Role, role), new(ClaimTypes.Name, "Test teacher") };
        var userId = Request.Headers["X-Test-User"].FirstOrDefault() ?? "5";
        if (userId != "MISSING") claims.Add(new(ClaimTypes.NameIdentifier, userId));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }
}
