using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Controllers.Admin;
using SIMS.Models;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers.Hieu;

namespace SIMS.Tests.Unit.Majors;

public sealed class MajorControllerTests
{
    private readonly FakeMajorService _service = new();
    private readonly MajorController _controller;

    public MajorControllerTests()
    {
        _controller = new MajorController(_service).WithTempData();
    }

    private static MajorFormViewModel Form(int id = 0) => new() { MajorId = id, Code = "it", Name = "CNTT" };

    [Fact]
    public void Controller_IsRestrictedToAdmin()
    {
        var attr = Assert.Single(typeof(MajorController).GetCustomAttributes(typeof(AuthorizeAttribute), true).Cast<AuthorizeAttribute>());
        Assert.Equal(Roles.Admin, attr.Roles);
    }

    [Fact]
    public async Task Index_PassesSearchSortFilter_ReturnsViewWithListPage()
    {
        var view = Assert.IsType<ViewResult>(await _controller.Index("it", MajorSort.MostStudents, MajorQuickFilter.Empty));

        Assert.Same(_service.ListPage, view.Model);
        Assert.Equal(("it", MajorSort.MostStudents, MajorQuickFilter.Empty), _service.LastListQuery);
    }

    [Fact]
    public async Task CreatePost_InvalidModel_ReturnsViewWithoutCallingService()
    {
        _controller.ModelState.AddModelError("Name", "Nhập tên chuyên ngành");

        var view = Assert.IsType<ViewResult>(await _controller.Create(Form()));

        Assert.IsType<MajorFormViewModel>(view.Model);
        Assert.Equal(0, _service.WriteCalls);
    }

    [Fact]
    public async Task CreatePost_DuplicateCode_AddsErrorOnCodeField()
    {
        _service.NextResult = MajorResult.DuplicateCode;

        Assert.IsType<ViewResult>(await _controller.Create(Form()));

        Assert.True(_controller.ModelState.ContainsKey(nameof(MajorFormViewModel.Code)));
    }

    [Fact]
    public async Task CreatePost_Success_RedirectsToIndexWithSuccessMessage()
    {
        var redirect = Assert.IsType<RedirectToActionResult>(await _controller.Create(Form()));

        Assert.Equal(nameof(MajorController.Index), redirect.ActionName);
        Assert.Contains("CNTT", _controller.TempData["Success"]?.ToString());
        Assert.Equal("it", _service.LastCreated!.Code); // chuẩn hóa là việc của Service
    }

    [Fact]
    public async Task EditGet_UnknownId_ReturnsNotFound()
    {
        Assert.IsType<NotFoundResult>(await _controller.Edit(999));
    }

    [Fact]
    public async Task EditGet_Existing_MapsEntityToForm()
    {
        _service.ById = new Major { MajorId = 7, Code = "SE", Name = "KTPM", Description = "Mô tả" };

        var view = Assert.IsType<ViewResult>(await _controller.Edit(7));

        var form = Assert.IsType<MajorFormViewModel>(view.Model);
        Assert.Equal((7, "SE", "KTPM", "Mô tả"), (form.MajorId, form.Code, form.Name, form.Description));
    }

    [Fact]
    public async Task EditPost_NotFound_ReturnsNotFound()
    {
        _service.NextResult = MajorResult.NotFound;

        Assert.IsType<NotFoundResult>(await _controller.Edit(Form(5)));
    }

    [Fact]
    public async Task EditPost_DuplicateCode_ReturnsViewWithCodeError()
    {
        _service.NextResult = MajorResult.DuplicateCode;

        Assert.IsType<ViewResult>(await _controller.Edit(Form(5)));

        Assert.True(_controller.ModelState.ContainsKey(nameof(MajorFormViewModel.Code)));
    }

    [Fact]
    public async Task EditPost_Success_PassesIdAndRedirects()
    {
        Assert.IsType<RedirectToActionResult>(await _controller.Edit(Form(5)));

        Assert.Equal(5, _service.LastUpdated!.MajorId);
        Assert.NotNull(_controller.TempData["Success"]);
    }

    [Theory]
    [InlineData(MajorResult.Success, "Success")]
    [InlineData(MajorResult.InUse, "Error")]
    [InlineData(MajorResult.NotFound, "Error")]
    public async Task Delete_MapsResultToTempDataAndRedirects(MajorResult result, string tempDataKey)
    {
        _service.NextResult = result;

        var redirect = Assert.IsType<RedirectToActionResult>(await _controller.Delete(3));

        Assert.Equal(nameof(MajorController.Index), redirect.ActionName);
        Assert.Equal(3, _service.LastDeletedId);
        Assert.NotNull(_controller.TempData[tempDataKey]);
    }
}
