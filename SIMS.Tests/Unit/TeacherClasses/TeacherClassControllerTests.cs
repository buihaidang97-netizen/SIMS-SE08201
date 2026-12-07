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

    private static string? MessageOf(ObjectResult result) =>
        result.Value!.GetType().GetProperty("message")!.GetValue(result.Value) as string;

    [Fact]
    public void Controller_IsRestrictedToTeacher_AndSaveRequiresAntiforgery()
    {
        var attr = Assert.Single(typeof(TeacherClassController).GetCustomAttributes<AuthorizeAttribute>(true));
        Assert.Equal(Roles.Teacher, attr.Roles);
        Assert.NotNull(typeof(TeacherClassController).GetMethod(nameof(TeacherClassController.SaveAttendance))!.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>());
    }

    [Fact]
    public async Task Index_PassesLoggedInTeacherAndFilters()
    {
        var view = Assert.IsType<ViewResult>(await _controller.Index("web", 2));

        Assert.Same(_service.List, view.Model);
        Assert.Equal((100, "web", (int?)2), _service.LastList);
    }

    [Fact]
    public async Task Details_Success_ReturnsViewAndWarningFromService()
    {
        _service.NextDetail = _service.NextDetail with { Message = "Dữ liệu điểm danh hiện có không hợp lệ." };

        var view = Assert.IsType<ViewResult>(await _controller.Details(7, 12));

        Assert.IsType<TeacherClassDetailViewModel>(view.Model);
        Assert.Equal("Dữ liệu điểm danh hiện có không hợp lệ.", view.ViewData["Warning"]);
        Assert.Equal((100, 7, (int?)12), _service.LastDetail);
    }

    [Fact]
    public async Task Details_OtherTeachersClass_Forbid_Missing_NotFound()
    {
        _service.NextDetail = TeacherClassOutcome<TeacherClassDetailViewModel>.Fail(TeacherClassResult.Forbidden);
        Assert.IsType<ForbidResult>(await _controller.Details(7, null));

        _service.NextDetail = TeacherClassOutcome<TeacherClassDetailViewModel>.Fail(TeacherClassResult.NotFound);
        Assert.IsType<NotFoundResult>(await _controller.Details(7, null));
    }

    [Fact]
    public async Task Board_ReturnsBoardPartial()
    {
        var partial = Assert.IsType<PartialViewResult>(await _controller.Board(7, 12));

        Assert.Equal("_Board", partial.ViewName);
    }

    [Fact]
    public async Task SaveAttendance_Success_ReturnsRefreshedBoardWithSuccessMessage()
    {
        var form = new TeacherAttendanceForm { ClassId = 7, SessionId = 12 };

        var partial = Assert.IsType<PartialViewResult>(await _controller.SaveAttendance(form));

        Assert.Equal("_Board", partial.ViewName);
        Assert.Equal("Đã lưu điểm danh 2 sinh viên.", partial.ViewData["Success"]);
        Assert.Same(form, _service.LastSave!.Value.Form);
    }

    [Theory]
    [InlineData(TeacherClassResult.SessionLocked, 409, "Chưa tới ngày học, chưa thể điểm danh buổi này.")]
    [InlineData(TeacherClassResult.AttendanceFailed, 422, "Danh sách sinh viên đã thay đổi.")]
    [InlineData(TeacherClassResult.Forbidden, 403, "Bạn không phụ trách lớp này.")]
    [InlineData(TeacherClassResult.NotFound, 404, "Không tìm thấy lớp hoặc buổi học.")]
    public async Task SaveAttendance_Failure_ReturnsStatusAndJsonMessage(TeacherClassResult result, int status, string message)
    {
        _service.NextSave = TeacherClassOutcome<TeacherClassDetailViewModel>.Fail(result,
            result is TeacherClassResult.Forbidden or TeacherClassResult.NotFound ? null : message);

        var objectResult = Assert.IsType<ObjectResult>(await _controller.SaveAttendance(new TeacherAttendanceForm()));

        Assert.Equal((status, message), (objectResult.StatusCode, MessageOf(objectResult)));
    }
}
