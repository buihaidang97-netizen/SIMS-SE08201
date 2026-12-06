using SIMS.Models;
using SIMS.Tests.Helpers.Hieu;

namespace SIMS.Tests.Unit.Majors;

public sealed class MajorFormViewModelTests
{
    private static MajorFormViewModel Valid() => new() { Code = "IT", Name = "Công nghệ thông tin", Description = "Mô tả" };

    [Fact]
    public void ValidForm_HasNoErrors()
    {
        Assert.Empty(HieuControllerTestHelper.ValidationErrors(Valid()));
    }

    [Theory]
    [InlineData("", "Tên", nameof(MajorFormViewModel.Code))]
    [InlineData("IT", "", nameof(MajorFormViewModel.Name))]
    public void RequiredFieldMissing_IsInvalid(string code, string name, string expectedField)
    {
        var form = Valid();
        form.Code = code;
        form.Name = name;

        Assert.Contains(expectedField, HieuControllerTestHelper.ValidationErrors(form));
    }

    [Theory]
    [InlineData(20, true)]
    [InlineData(21, false)]
    public void CodeLength_Boundary20(int length, bool valid)
    {
        var form = Valid();
        form.Code = new string('A', length);

        Assert.Equal(valid, !HieuControllerTestHelper.ValidationErrors(form).Contains(nameof(MajorFormViewModel.Code)));
    }

    [Fact]
    public void DescriptionOver1000Chars_IsInvalid()
    {
        var form = Valid();
        form.Description = new string('x', 1001);

        Assert.Contains(nameof(MajorFormViewModel.Description), HieuControllerTestHelper.ValidationErrors(form));
    }
}
