using System.Reflection;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Controllers.Teacher;
using SIMS.Models;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers.Hieu;

namespace SIMS.Tests.Unit.TeacherClasses;

public sealed class TeacherClassControllerTests
{
    private readonly FakeTeacherClassService _service = new();
    private readonly TeacherClassController _controller;

    public TeacherClassControllerTests()
    {
        _controller = new TeacherClassController(_service).WithTempData();
        _controller.ControllerContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "100"), new Claim(ClaimTypes.Role, Roles.Teacher)], "Test"));
    }

    [Fact]
    public void Controller_IsRestrictedToTeacher_AndHasNoPostActions()
    {
        var attr = Assert.Single(typeof(TeacherClassController).GetCustomAttributes<AuthorizeAttribute>(true));
        Assert.Equal(Roles.Teacher, attr.Roles);
        Assert.DoesNotContain(typeof(TeacherClassController).GetMethods(), m => m.GetCustomAttribute<HttpPostAttribute>() != null);
    }

    [Fact]
    public async Task Index_PassesLoggedInTeacherAndFilters()
    {
        var view = Assert.IsType<ViewResult>(await _controller.Index("web", 2));

        Assert.Same(_service.List, view.Model);
        Assert.Equal((100, "web", (int?)2), _service.LastList);
    }

    [Fact]
    public async Task Index_PassesQuickFilter()
    {
        await _controller.Index(null, null, TeacherClassQuickFilter.Today);

        Assert.Equal(TeacherClassQuickFilter.Today, _service.LastQuickFilter);
    }

    [Fact]
    public async Task Details_Success_ReturnsViewForLoggedInTeacher()
    {
        var view = Assert.IsType<ViewResult>(await _controller.Details(7));

        Assert.IsType<TeacherClassDetailViewModel>(view.Model);
        Assert.Equal((100, 7), _service.LastDetail);
    }

    [Fact]
    public async Task Details_OtherTeachersClass_Forbid_Missing_NotFound()
    {
        _service.NextDetail = TeacherClassOutcome<TeacherClassDetailViewModel>.Fail(TeacherClassResult.Forbidden);
        Assert.IsType<ForbidResult>(await _controller.Details(7));

        _service.NextDetail = TeacherClassOutcome<TeacherClassDetailViewModel>.Fail(TeacherClassResult.NotFound);
        Assert.IsType<NotFoundResult>(await _controller.Details(7));
    }
}
