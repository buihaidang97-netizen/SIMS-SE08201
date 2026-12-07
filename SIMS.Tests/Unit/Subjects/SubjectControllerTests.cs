using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Controllers.Admin;
using SIMS.Models;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers.Hieu;

namespace SIMS.Tests.Unit.Subjects;

public sealed class SubjectControllerTests
{
    private readonly FakeSubjectService _service = new();
    private readonly SubjectController _controller;

    public SubjectControllerTests()
    {
        _controller = new SubjectController(_service).WithTempData();
    }

    private static SubjectFormViewModel Form(int id = 0) =>
        new() { SubjectId = id, Code = "web301", Name = "Web", Credits = 3, MajorId = 1, PrerequisiteId = 9 };

    [Fact]
    public void Controller_IsRestrictedToAdmin()
    {
        var attr = Assert.Single(typeof(SubjectController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
        Assert.Equal(Roles.Admin, attr.Roles);
    }

    [Fact]
    public async Task Index_PassesFilters_ReturnsViewWithListPage()
    {
        var view = Assert.IsType<ViewResult>(await _controller.Index("web", 2, 3, SubjectQuickFilter.Teaching));

        Assert.Same(_service.ListPage, view.Model);
        Assert.Equal(("web", (int?)2, (int?)3, SubjectQuickFilter.Teaching), _service.LastListQuery);
    }

    [Fact]
    public async Task CreateGet_LoadsMajorAndPrerequisiteOptions()
    {
        var view = Assert.IsType<ViewResult>(await _controller.Create());

        var form = Assert.IsType<SubjectFormViewModel>(view.Model);
        Assert.Same(_service.MajorOptions, form.MajorOptions);
        Assert.Same(_service.PrerequisiteOptions, form.PrerequisiteOptions);
    }

    [Fact]
    public async Task CreatePost_InvalidModel_ReloadsOptionsWithoutCallingService()
    {
        _controller.ModelState.AddModelError("Credits", "Số tín chỉ phải lớn hơn 0");

        var view = Assert.IsType<ViewResult>(await _controller.Create(Form()));

        Assert.NotEmpty(Assert.IsType<SubjectFormViewModel>(view.Model).MajorOptions);
        Assert.Equal(0, _service.WriteCalls);
    }

    [Theory]
    [InlineData(SubjectResult.DuplicateCode, nameof(SubjectFormViewModel.Code))]
    [InlineData(SubjectResult.MajorNotFound, nameof(SubjectFormViewModel.MajorId))]
    public async Task CreatePost_RuleViolation_AddsErrorOnMatchingField(SubjectResult result, string field)
    {
        _service.NextResult = result;

        var view = Assert.IsType<ViewResult>(await _controller.Create(Form()));

        Assert.True(_controller.ModelState.ContainsKey(field));
        Assert.NotEmpty(Assert.IsType<SubjectFormViewModel>(view.Model).MajorOptions);
    }

    [Fact]
    public async Task CreatePost_Success_MapsFormAndRedirectsWithMessage()
    {
        var redirect = Assert.IsType<RedirectToActionResult>(await _controller.Create(Form()));

        Assert.Equal(nameof(SubjectController.Index), redirect.ActionName);
        Assert.Contains("WEB301", _controller.TempData["Success"]?.ToString());
        Assert.Equal((1, 3, (int?)9), (_service.LastCreated!.MajorId, _service.LastCreated.Credits, _service.LastCreated.PrerequisiteId));
    }

    [Fact]
    public async Task EditGet_UnknownId_ReturnsNotFound()
    {
        Assert.IsType<NotFoundResult>(await _controller.Edit(999));
    }

    [Fact]
    public async Task EditGet_Existing_MapsEntityAndExcludesItselfFromPrerequisites()
    {
        _service.ById = new Subject { SubjectId = 7, Code = "PRO192", Name = "OOP", Credits = 4, MajorId = 2, PrerequisiteId = 9 };

        var view = Assert.IsType<ViewResult>(await _controller.Edit(7));

        var form = Assert.IsType<SubjectFormViewModel>(view.Model);
        Assert.Equal((7, "PRO192", 4, 2, (int?)9), (form.SubjectId, form.Code, form.Credits, form.MajorId, form.PrerequisiteId));
        Assert.Equal(7, _service.LastOptionsExcludeId);
    }

    [Fact]
    public async Task EditPost_NotFound_ReturnsNotFound()
    {
        _service.NextResult = SubjectResult.NotFound;

        Assert.IsType<NotFoundResult>(await _controller.Edit(Form(5)));
    }

    [Fact]
    public async Task EditPost_Success_PassesIdAndRedirects()
    {
        Assert.IsType<RedirectToActionResult>(await _controller.Edit(Form(5)));

        Assert.Equal(5, _service.LastUpdated!.SubjectId);
        Assert.NotNull(_controller.TempData["Success"]);
    }

    [Theory]
    [InlineData(SubjectResult.Success, "Success")]
    [InlineData(SubjectResult.InUse, "Error")]
    [InlineData(SubjectResult.NotFound, "Error")]
    public async Task Delete_MapsResultToTempDataAndRedirects(SubjectResult result, string tempDataKey)
    {
        _service.NextResult = result;

        Assert.IsType<RedirectToActionResult>(await _controller.Delete(3));

        Assert.Equal(3, _service.LastDeletedId);
        Assert.NotNull(_controller.TempData[tempDataKey]);
    }
}
