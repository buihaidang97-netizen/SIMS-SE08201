using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using SIMS.Controllers.Teacher;
using SIMS.Models;
using SIMS.Preview;
using Xunit;

namespace SIMS.Tests.Unit;

public class AttendancePreviewTests
{
    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Preview_OutsideDevelopment_RejectsReadAndPost(string environmentName)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environmentName });
        var controller = new AttendancePreviewController(builder.Environment);

        Assert.IsType<NotFoundResult>(controller.Index(10, 101));
        Assert.IsType<NotFoundResult>(controller.Check(Form((21, "P"), (22, "A"), (23, "L"))));
    }

    [Fact]
    public void Create_SessionFromAnotherClass_RejectsSelection()
    {
        Assert.Null(AttendancePreviewData.Create(10, 201));
        Assert.Null(AttendancePreviewData.Create(null, 101));
    }

    [Fact]
    public void Create_UnmarkedAndExistingSessions_AreIndependent()
    {
        var unmarked = AttendancePreviewData.Create(10, 101)!;
        var existing = AttendancePreviewData.Create(10, 102)!;

        Assert.All(unmarked.Students, student => Assert.Null(student.Status));
        Assert.Equal(new[] { "P", "A", "L" }, existing.Students.Select(student => student.Status));
        existing.Students[0].FullName = "Changed locally";
        Assert.NotEqual(existing.Students[0].FullName, AttendancePreviewData.Create(10, 102)!.Students[0].FullName);
    }

    [Fact]
    public void ApplySubmission_ReorderedStudents_KeepsTrustedIdentityAndRowOrder()
    {
        var sheet = AttendancePreviewData.Create(10, 101)!;
        var name = sheet.Students.Single(student => student.StudentId == 23).FullName;
        var form = Form((23, "L"), (21, "P"), (22, "A"));
        form.Students![0].Note = "Đến muộn 10 phút";

        Assert.Null(AttendancePreviewData.ApplySubmission(sheet, form));
        Assert.Equal(23, sheet.Students[0].StudentId);
        Assert.Equal(name, sheet.Students[0].FullName);
        Assert.Null(sheet.Students[0].StudentCode);
        Assert.Equal("L", sheet.Students[0].Status);
        Assert.Equal("Đến muộn 10 phút", sheet.Students[0].Note);
    }

    [Fact]
    public void ApplySubmission_UnknownStudent_RejectsWholeSubmission()
    {
        var sheet = AttendancePreviewData.Create(10, 101)!;

        Assert.NotNull(AttendancePreviewData.ApplySubmission(sheet, Form((21, "P"), (22, "A"), (24, "L"))));
        Assert.All(sheet.Students, student => Assert.Null(student.Status));
    }

    [Fact]
    public void ApplySubmission_DuplicateStudent_RejectsWholeSubmission()
    {
        var sheet = AttendancePreviewData.Create(10, 101)!;

        Assert.NotNull(AttendancePreviewData.ApplySubmission(sheet, Form((21, "P"), (21, "A"), (23, "L"))));
        Assert.All(sheet.Students, student => Assert.Null(student.Status));
    }

    [Fact]
    public void ApplySubmission_ValidChoices_DoNotPersistAcrossPageLoads()
    {
        var sheet = AttendancePreviewData.Create(10, 101)!;

        Assert.Null(AttendancePreviewData.ApplySubmission(sheet, Form((21, "P"), (22, "A"), (23, "L"))));
        Assert.Equal(new[] { "P", "A", "L" }, sheet.Students.Select(student => student.Status));
        Assert.All(AttendancePreviewData.Create(10, 101)!.Students, student => Assert.Null(student.Status));
    }

    [Fact]
    public void ApplySubmission_EmptyRoster_RejectsSubmission()
    {
        Assert.NotNull(AttendancePreviewData.ApplySubmission(AttendancePreviewData.Create(11, 201)!, Form()));
    }

    private static AttendanceFormViewModel Form(params (int StudentId, string Status)[] students) => new()
    {
        ClassRoomId = 10,
        ClassSessionId = 101,
        Students = students.Select(student => new AttendanceStudentFormViewModel
        {
            StudentId = student.StudentId,
            Status = student.Status
        }).ToList()
    };
}
