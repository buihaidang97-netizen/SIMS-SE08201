using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Controllers.Admin;
using SIMS.Models;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers.Hieu;
using SIMS.Tests.Unit.Enrollments;

namespace SIMS.Tests.Unit.Classes;

public sealed class ClassControllerTests
{
    private readonly FakeClassService _service = new();
    private readonly FakeClassSessionService _sessions = new();
    private readonly FakeEnrollmentService _enrollments = new();
    private readonly ClassController _controller;

    public ClassControllerTests()
    {
        _controller = new ClassController(_service, _sessions, _enrollments).WithTempData();
        _controller.ControllerContext.HttpContext.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "1"), new Claim(ClaimTypes.Role, Roles.Admin)], "Test"));
    }

    private static ClassFormViewModel CreateForm() => new()
    {
        Code = "se1801", MajorId = 1, SubjectId = 10, Capacity = 30, Semester = "2026.1",
        RoomId = 1, StartDate = new DateTime(2026, 12, 7), TotalSessions = 15,
        Picks = [new SchedulePick { Day = DayOfWeek.Thursday, SlotNumber = 2 }]
    };

    private static ClassSessionEditDto Session(int classStatus = 1) =>
        new(5, 7, "SE1801", 3, new DateTime(2026, 12, 10), 2, 1, "P101", classStatus, false);

    [Fact]
    public void Controller_IsRestrictedToAdmin()
    {
        var attr = Assert.Single(typeof(ClassController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
        Assert.Equal(Roles.Admin, attr.Roles);
    }

    [Fact]
    public async Task Details_Found_ReturnsDetailWithEnrollPanelAndPassesFilter()
    {
        _service.Detail = new ClassDetailDto(7, "SE1801", null, "CNTT", "WEB301", "Web", null, 30, null, 1, null, null, 0, [], []);

        var view = Assert.IsType<ViewResult>(await _controller.Details(7, "an", 0));

        var model = Assert.IsType<ClassDetailPageViewModel>(view.Model);
        Assert.Same(_service.Detail, model.Detail);
        Assert.Same(_enrollments.Panel, model.Enroll);
        Assert.Equal((7, "an", (int?)0), _enrollments.LastPanel);
    }

    [Fact]
    public async Task Details_Missing_ReturnsNotFound()
    {
        Assert.IsType<NotFoundResult>(await _controller.Details(404, null, null));
    }

    [Fact]
    public async Task Index_PassesFilters_ReturnsViewWithListPage()
    {
        var view = Assert.IsType<ViewResult>(await _controller.Index("se", 1, 10, "2026.1", ClassQuickFilter.Full));

        Assert.Same(_service.ListPage, view.Model);
        Assert.Equal(("se", (int?)1, (int?)10, "2026.1", ClassQuickFilter.Full), _service.LastListQuery);
    }

    [Fact]
    public async Task CreatePost_MissingStartRoomAndPicks_ReturnsViewWithoutCallingService()
    {
        var form = CreateForm();
        form.StartDate = null;
        form.RoomId = null;
        form.Picks = [];

        var view = Assert.IsType<ViewResult>(await _controller.Create(form));

        Assert.True(_controller.ModelState.ContainsKey(nameof(ClassFormViewModel.StartDate)));
        Assert.True(_controller.ModelState.ContainsKey(nameof(ClassFormViewModel.RoomId)));
        Assert.NotEmpty(Assert.IsType<ClassFormViewModel>(view.Model).Options.Majors);
        Assert.Equal(0, _service.WriteCalls);
    }

    [Fact]
    public async Task CreatePost_PassesScheduleToService()
    {
        await _controller.Create(CreateForm());

        Assert.Equal((15, 1), (_service.LastSchedule!.TotalSessions, _service.LastSchedule.RoomId));
        Assert.Equal(DayOfWeek.Thursday, Assert.Single(_service.LastSchedule.Picks).Day);
        Assert.Equal((1, 10), (_service.LastInfo!.MajorId!.Value, _service.LastInfo.SubjectId));
    }

    [Theory]
    [InlineData(ClassResult.DuplicateCode, nameof(ClassFormViewModel.Code))]
    [InlineData(ClassResult.SubjectNotInMajor, nameof(ClassFormViewModel.SubjectId))]
    [InlineData(ClassResult.InvalidTeacher, nameof(ClassFormViewModel.TeacherId))]
    public async Task CreatePost_RuleViolation_AddsErrorOnMatchingField(ClassResult result, string field)
    {
        _service.NextResult = ClassOperationResult.Fail(result);

        Assert.IsType<ViewResult>(await _controller.Create(CreateForm()));

        Assert.True(_controller.ModelState.ContainsKey(field));
    }

    [Fact]
    public async Task CreatePost_ScheduleConflict_ShowsConflictTable()
    {
        var conflict = new ScheduleConflictDto(new DateTime(2026, 12, 24), 2, "CLS09", "Trùng phòng");
        _service.NextResult = new ClassOperationResult(ClassResult.ScheduleConflict, Conflicts: [conflict]);

        var view = Assert.IsType<ViewResult>(await _controller.Create(CreateForm()));

        Assert.Equal(conflict, Assert.Single(Assert.IsType<ClassFormViewModel>(view.Model).Conflicts));
        Assert.False(_controller.ModelState.IsValid);
    }

    [Fact]
    public async Task CreatePost_Success_RedirectsToDetailsWithMessage()
    {
        var redirect = Assert.IsType<RedirectToActionResult>(await _controller.Create(CreateForm()));

        Assert.Equal((nameof(ClassController.Details), (object?)7), (redirect.ActionName, redirect.RouteValues!["id"]));
        Assert.Contains("SE1801", _controller.TempData["Success"]?.ToString());
    }

    [Fact]
    public async Task CreatePost_ConfirmedConflict_PassesFlagAndWarnsAfterCreate()
    {
        var form = CreateForm();
        form.ConfirmConflicts = true;
        _service.NextResult = new ClassOperationResult(ClassResult.Success, 7, [new(new DateTime(2026, 12, 24), 2, "CLS09", "Trùng phòng")]);

        Assert.IsType<RedirectToActionResult>(await _controller.Create(form));

        Assert.True(_service.LastSchedule!.AllowConflicts);
        Assert.Contains("trùng lịch 1 buổi", _controller.TempData["Warning"]?.ToString());
    }

    [Fact]
    public async Task CreatePost_WithoutConfirm_DoesNotAllowConflicts()
    {
        await _controller.Create(CreateForm());

        Assert.False(_service.LastSchedule!.AllowConflicts);
        Assert.False(_controller.TempData.ContainsKey("Warning"));
    }

    [Fact]
    public async Task CreatePost_WithoutCapacityAndSemester_IsAccepted()
    {
        var form = CreateForm();
        form.Semester = null;

        Assert.IsType<RedirectToActionResult>(await _controller.Create(form));
        Assert.Equal(1, _service.WriteCalls);
    }

    [Fact]
    public async Task EditGet_UnknownId_ReturnsNotFound()
    {
        Assert.IsType<NotFoundResult>(await _controller.Edit(999));
    }

    [Fact]
    public async Task EditGet_Existing_MapsEntityToForm()
    {
        _service.ById = new ClassRoom { ClassId = 7, Code = "SE1801", MajorId = 1, SubjectId = 10, TeacherId = 100, Capacity = 35, Semester = "2026.1", Status = 1 };

        var form = Assert.IsType<ClassFormViewModel>(Assert.IsType<ViewResult>(await _controller.Edit(7)).Model);

        Assert.Equal((7, "SE1801", 1, 10, (int?)100, 35, "2026.1"), (form.ClassId, form.Code, form.MajorId, form.SubjectId, form.TeacherId, form.Capacity, form.Semester));
        Assert.False(form.IsCreate);
    }

    [Fact]
    public async Task EditPost_WithoutSemester_IsAccepted()
    {
        var form = CreateForm();
        form.ClassId = 7;
        form.Semester = null;

        Assert.IsType<RedirectToActionResult>(await _controller.Edit(form));

        Assert.Null(_service.LastInfo!.Semester);
    }

    [Fact]
    public async Task EditPost_CapacityBelowEnrolled_AddsErrorOnCapacity()
    {
        _service.NextResult = ClassOperationResult.Fail(ClassResult.CapacityBelowEnrolled);
        var form = CreateForm();
        form.ClassId = 7;

        Assert.IsType<ViewResult>(await _controller.Edit(form));

        Assert.True(_controller.ModelState.ContainsKey(nameof(ClassFormViewModel.Capacity)));
    }

    [Fact]
    public async Task EditPost_Success_RedirectsToDetails()
    {
        var form = CreateForm();
        form.ClassId = 7;

        var redirect = Assert.IsType<RedirectToActionResult>(await _controller.Edit(form));

        Assert.Equal(nameof(ClassController.Details), redirect.ActionName);
        Assert.Equal(7, _service.LastInfo!.ClassId);
    }

    [Fact]
    public async Task Details_UnknownId_ReturnsNotFound()
    {
        Assert.IsType<NotFoundResult>(await _controller.Details(999));
    }

    [Theory]
    [InlineData(ClassResult.Success, "Success")]
    [InlineData(ClassResult.InUse, "Error")]
    [InlineData(ClassResult.NotFound, "Error")]
    public async Task Delete_MapsResultToTempData(ClassResult result, string key)
    {
        _service.NextDeleteResult = result;

        Assert.IsType<RedirectToActionResult>(await _controller.Delete(7));

        Assert.NotNull(_controller.TempData[key]);
    }

    [Fact]
    public async Task Busy_ReturnsJsonWithIsoDate()
    {
        _service.Busy = [new ScheduleConflictDto(new DateTime(2026, 12, 10), 2, "CLS01", "Trùng phòng")];

        var json = Assert.IsType<JsonResult>(await _controller.Busy(1, null, new DateTime(2026, 12, 7), new DateTime(2026, 12, 13), null));

        var text = JsonSerializer.Serialize(json.Value);
        Assert.Contains("\"date\":\"2026-12-10\"", text);
        Assert.Contains("\"classCode\":\"CLS01\"", text);
    }

    [Fact]
    public async Task RescheduleGet_UnknownSession_ReturnsNotFound()
    {
        Assert.IsType<NotFoundResult>(await _controller.Reschedule(999));
    }

    private RescheduleSessionViewModel MoveForm() => new()
    {
        SessionId = 5, NewDate = new DateTime(2026, 12, 18), SlotNumber = 3, RoomId = 2, Reason = "Bảo trì / điều chuyển phòng học"
    };

    [Fact]
    public async Task ReschedulePost_Locked_RedirectsToDetailsWithError()
    {
        _sessions.Session = Session();
        _sessions.NextResult = new ClassOperationResult(ClassResult.SessionLocked, 7);

        var redirect = Assert.IsType<RedirectToActionResult>(await _controller.Reschedule(MoveForm()));

        Assert.Equal(nameof(ClassController.Details), redirect.ActionName);
        Assert.NotNull(_controller.TempData["Error"]);
    }

    [Fact]
    public async Task ReschedulePost_Conflict_ReturnsViewWithConflicts()
    {
        _sessions.Session = Session();
        _sessions.NextResult = new ClassOperationResult(ClassResult.ScheduleConflict, 7, [new(new DateTime(2026, 12, 18), 3, "CLS30", "Trùng phòng")]);

        var view = Assert.IsType<ViewResult>(await _controller.Reschedule(MoveForm()));

        Assert.Single(Assert.IsType<RescheduleSessionViewModel>(view.Model).Conflicts);
    }

    [Theory]
    [InlineData(true, "gửi thông báo")]
    [InlineData(false, "Chưa gửi được thông báo")]
    public async Task ReschedulePost_Success_UsesLoggedInAdminAndReportsNotification(bool sent, string message)
    {
        _sessions.Session = Session();
        _sessions.NextResult = new ClassOperationResult(ClassResult.Success, 7, NotificationSent: sent);

        Assert.IsType<RedirectToActionResult>(await _controller.Reschedule(MoveForm()));

        Assert.Equal(1, _sessions.LastActor);
        Assert.Equal((5, 3, 2), (_sessions.LastReschedule!.SessionId, _sessions.LastReschedule.SlotNumber, _sessions.LastReschedule.RoomId));
        Assert.Contains(message, _controller.TempData["Success"]?.ToString());
    }
}
