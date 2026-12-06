using SIMS.Models;
using SIMS.Tests.Helpers.Hieu;

namespace SIMS.Tests.Unit.Classes;

public sealed class ClassFormViewModelTests
{
    private static ClassFormViewModel Valid() =>
        new() { Code = "SE1801", MajorId = 1, SubjectId = 10, TotalSessions = 15 };

    [Fact]
    public void ValidForm_HasNoErrors()
    {
        Assert.Empty(HieuControllerTestHelper.ValidationErrors(Valid()));
    }

    [Theory]
    [InlineData(nameof(ClassFormViewModel.MajorId))]
    [InlineData(nameof(ClassFormViewModel.SubjectId))]
    public void MajorOrSubjectNotChosen_IsInvalid(string field)
    {
        var form = Valid();
        if (field == nameof(ClassFormViewModel.MajorId)) form.MajorId = 0; else form.SubjectId = 0;

        Assert.Contains(field, HieuControllerTestHelper.ValidationErrors(form));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(500, true)]
    public void Capacity_MustBePositive(int capacity, bool valid)
    {
        var form = Valid();
        form.Capacity = capacity;

        Assert.Equal(valid, !HieuControllerTestHelper.ValidationErrors(form).Contains(nameof(ClassFormViewModel.Capacity)));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, true)]
    [InlineData(200, true)]
    [InlineData(201, false)]
    public void TotalSessions_Between1And200(int total, bool valid)
    {
        var form = Valid();
        form.TotalSessions = total;

        Assert.Equal(valid, !HieuControllerTestHelper.ValidationErrors(form).Contains(nameof(ClassFormViewModel.TotalSessions)));
    }

    [Fact]
    public void MissingCode_IsInvalid()
    {
        var form = Valid();
        form.Code = "";

        Assert.Contains(nameof(ClassFormViewModel.Code), HieuControllerTestHelper.ValidationErrors(form));
    }

    [Fact]
    public void SemesterOptionalOnCreate_ButLimitedTo20Chars()
    {
        var form = Valid();
        Assert.DoesNotContain(nameof(ClassFormViewModel.Semester), HieuControllerTestHelper.ValidationErrors(form));

        form.Semester = new string('9', 21);
        Assert.Contains(nameof(ClassFormViewModel.Semester), HieuControllerTestHelper.ValidationErrors(form));
    }
}
