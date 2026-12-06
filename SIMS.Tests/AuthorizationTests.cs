using Microsoft.AspNetCore.Authorization;
using SIMS.Controllers;
using SIMS.Controllers.Admin;
using SIMS.SimsDB.Entities;
using Xunit;

namespace SIMS.Tests;

public class AuthorizationTests
{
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

    [Fact]
    public void MajorController_RestrictedToAdmin()
    {
        var attr = typeof(MajorController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>()
            .SingleOrDefault();

        Assert.NotNull(attr);
        Assert.Equal(Roles.Admin, attr!.Roles);
    }

    [Fact]
    public void SubjectController_RestrictedToAdmin()
    {
        var attr = typeof(SubjectController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .Cast<AuthorizeAttribute>()
            .SingleOrDefault();

        Assert.NotNull(attr);
        Assert.Equal(Roles.Admin, attr!.Roles);
    }

    [Fact]
    public void DashboardController_RequiresLogin()
    {
        Assert.NotEmpty(typeof(DashboardController).GetCustomAttributes(typeof(AuthorizeAttribute), true));
    }

    [Fact]
    public void ProfileController_RequiresLogin()
    {
        Assert.NotEmpty(typeof(ProfileController).GetCustomAttributes(typeof(AuthorizeAttribute), true));
    }
}
