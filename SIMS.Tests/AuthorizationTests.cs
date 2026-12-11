using Microsoft.AspNetCore.Authorization;
using SIMS.Controllers;
using SIMS.Controllers.Admin;
using SIMS.SimsDB.Entities;
using Xunit;

namespace SIMS.Tests;

public class AuthorizationTests
{
    /// <summary>Kiểm tra UsersController bắt buộc gắn [Authorize(Roles = "ADMIN")] để chặn Teacher và Student.</summary>
    [Fact]
    public void UsersController_RestrictedToAdmin()
    {
        var attr = typeof(UsersController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>()
            .SingleOrDefault();

        Assert.NotNull(attr);
        Assert.Equal(Roles.Admin, attr!.Roles);
    }

    /// <summary>Kiểm tra DashboardController bắt buộc đã đăng nhập ([Authorize]).</summary>
    [Fact]
    public void DashboardController_RequiresLogin()
    {
        Assert.NotEmpty(typeof(DashboardController).GetCustomAttributes(typeof(AuthorizeAttribute), true));
    }

    /// <summary>Kiểm tra ProfileController bắt buộc đã đăng nhập ([Authorize]).</summary>
    [Fact]
    public void ProfileController_RequiresLogin()
    {
        Assert.NotEmpty(typeof(ProfileController).GetCustomAttributes(typeof(AuthorizeAttribute), true));
    }
}
