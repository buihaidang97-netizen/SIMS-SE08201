using SIMS.Models;
using SIMS.Tests.Helpers.Hieu;

namespace SIMS.Tests.Unit.Subjects;

public sealed class SubjectFormViewModelTests
{
    private static SubjectFormViewModel Valid() =>
        new() { Code = "WEB301", Name = "Lập trình Web", Credits = 3, MajorId = 1 };

    [Fact]
    public void ValidForm_WithoutPrerequisite_HasNoErrors()
    {
        Assert.Empty(HieuControllerTestHelper.ValidationErrors(Valid()));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(-1, false)]
    [InlineData(1, true)]
    [InlineData(100, true)] // không giới hạn trên
    public void Credits_MustBePositive_NoUpperLimit(int credits, bool valid)
    {
        var form = Valid();
        form.Credits = credits;

        Assert.Equal(valid, !HieuControllerTestHelper.ValidationErrors(form).Contains(nameof(SubjectFormViewModel.Credits)));
    }

    [Fact]
    public void MajorNotChosen_IsInvalid()
    {
        var form = Valid();
        form.MajorId = 0;

        Assert.Contains(nameof(SubjectFormViewModel.MajorId), HieuControllerTestHelper.ValidationErrors(form));
    }

    [Theory]
    [InlineData("", "Tên", nameof(SubjectFormViewModel.Code))]
    [InlineData("WEB301", "", nameof(SubjectFormViewModel.Name))]
    public void RequiredFieldMissing_IsInvalid(string code, string name, string expectedField)
    {
        var form = Valid();
        form.Code = code;
        form.Name = name;

        Assert.Contains(expectedField, HieuControllerTestHelper.ValidationErrors(form));
    }

    [Fact]
    public void TooLongCodeOrName_IsInvalid()
    {
        var form = Valid();
        form.Code = new string('A', 21);
        form.Name = new string('B', 201);

        var errors = HieuControllerTestHelper.ValidationErrors(form);
        Assert.Contains(nameof(SubjectFormViewModel.Code), errors);
        Assert.Contains(nameof(SubjectFormViewModel.Name), errors);
    }
}
