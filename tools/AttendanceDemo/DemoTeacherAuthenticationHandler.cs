using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;
using SIMS.SimsDB.Entities;

namespace SIMS.AttendanceDemo;

// Danh tính cố định của host demo local; không đọc role/UserId từ form hoặc header.
public sealed class DemoTeacherAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public DemoTeacherAuthenticationHandler(IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger, UrlEncoder encoder) : base(options, logger, encoder) { }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var claims = new[]
        {
            new Claim(ClaimTypes.NameIdentifier, "5"),
            new Claim(ClaimTypes.Name, "Giảng viên demo"),
            new Claim(ClaimTypes.Role, Roles.Teacher)
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name)));
    }
}
