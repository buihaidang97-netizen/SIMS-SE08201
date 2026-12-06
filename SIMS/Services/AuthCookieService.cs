using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using SIMS.Interfaces;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public class AuthCookieService : IAuthCookieService
{
    private readonly IHttpContextAccessor _http;

    public AuthCookieService(IHttpContextAccessor http)
    {
        _http = http;
    }

    private HttpContext Context => _http.HttpContext
        ?? throw new InvalidOperationException("HttpContext không khả dụng.");

    /// <summary>Cấp cookie đăng nhập với bộ claim chuẩn, cờ hồ sơ và trạng thái duyệt (nếu chưa Active).</summary>
    public Task SignInAsync(User user, bool profileIncomplete = false, string? accountStatus = null)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role)
        };
        if (profileIncomplete)
            claims.Add(new Claim("profile_incomplete", "true"));
        if (!string.IsNullOrEmpty(accountStatus) && accountStatus != UserStatuses.Active)
            claims.Add(new Claim("account_status", accountStatus));

        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        return Context.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
    }

    /// <summary>Đăng xuất và xóa cookie phiên hiện tại.</summary>
    public Task SignOutAsync() =>
        Context.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
}

