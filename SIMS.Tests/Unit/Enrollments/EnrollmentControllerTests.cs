using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Controllers.Admin;
using SIMS.Models;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers.Hieu;

namespace SIMS.Tests.Unit.Enrollments;

public sealed class EnrollmentControllerTests
{
    private readonly FakeEnrollmentService _service = new();
    private readonly EnrollmentController _controller;

    public EnrollmentControllerTests()
    {
        _controller = new EnrollmentController(_service).WithTempData();
    }

    private static EnrollmentOutcomeDto Outcome(int id, EnrollmentResult result) => new(id, "ST" + id, "SV " + id, result);

    private static void AssertBackToClass(IActionResult result, int classId = 7)
    {
        var redirect = Assert.IsType<RedirectToActionResult>(result);
        Assert.Equal(("Class", nameof(ClassController.Details), (object?)classId), (redirect.ControllerName, redirect.ActionName, redirect.RouteValues!["id"]));
    }

    [Fact]
    public void Controller_IsRestrictedToAdmin()
    {
        var attr = Assert.Single(typeof(EnrollmentController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
        Assert.Equal(Roles.Admin, attr.Roles);
    }

    [Fact]
    public async Task Enroll_NoStudentSelected_ShowsErrorWithoutCallingService()
    {
        var result = await _controller.Enroll(7, [], "an", 0);

        AssertBackToClass(result);
        Assert.Equal(("an", (object?)0), (((RedirectToActionResult)result).RouteValues!["q"], ((RedirectToActionResult)result).RouteValues!["major"]));
        Assert.Contains("Chọn ít nhất 1 sinh viên", _controller.TempData["Error"]?.ToString());
        Assert.Equal(0, _service.EnrollCalls);
    }

    [Fact]
    public async Task Enroll_AllAccepted_ShowsSuccessCount()
    {
        _service.NextBatch = new(EnrollmentResult.Success, [Outcome(1, EnrollmentResult.Success), Outcome(2, EnrollmentResult.Success)]);

        AssertBackToClass(await _controller.Enroll(7, [1, 2], null, null));

        Assert.Equal("Đã xếp 2 sinh viên vào lớp.", _controller.TempData["Success"]);
        Assert.Null(_controller.TempData["Warning"]);
    }

    [Fact]
    public async Task Enroll_SomeRejected_ListsReasonsInWarning()
    {
        _service.NextBatch = new(EnrollmentResult.Success,
            [Outcome(1, EnrollmentResult.Success), Outcome(2, EnrollmentResult.MajorMismatch), Outcome(3, EnrollmentResult.ClassFull)]);

        await _controller.Enroll(7, [1, 2, 3], null, null);

        var warning = _controller.TempData["Warning"]?.ToString();
        Assert.StartsWith("2 sinh viên bị từ chối", warning);
        Assert.Contains("[ST2] SV 2: khác ngành với lớp", warning);
        Assert.Contains("[ST3] SV 3: lớp đã đủ sĩ số", warning);
    }

    [Fact]
    public async Task Enroll_ClassClosed_ShowsError()
    {
        _service.NextBatch = EnrollBatchResult.Fail(EnrollmentResult.ClassClosed);

        AssertBackToClass(await _controller.Enroll(7, [1], null, null));

        Assert.Contains("lớp đã kết thúc", _controller.TempData["Error"]?.ToString());
    }

    [Fact]
    public async Task Enroll_ClassNotFound_ReturnsNotFound()
    {
        _service.NextBatch = EnrollBatchResult.Fail(EnrollmentResult.ClassNotFound);

        Assert.IsType<NotFoundResult>(await _controller.Enroll(404, [1], null, null));
    }

    [Theory]
    [InlineData(EnrollmentResult.Success, "Success", "Đã xóa sinh viên khỏi lớp.")]
    [InlineData(EnrollmentResult.HasLearningData, "Error", "Không thể xóa: sinh viên đã có điểm danh hoặc bài nộp trong lớp.")]
    [InlineData(EnrollmentResult.NotEnrolled, "Error", "Sinh viên không có trong lớp.")]
    public async Task Remove_MapsResultToMessage(EnrollmentResult result, string key, string message)
    {
        _service.NextRemove = result;

        AssertBackToClass(await _controller.Remove(7, 100));

        Assert.Equal(message, _controller.TempData[key]);
    }
}
