using SIMS.Services;

namespace SIMS.Tests.Unit.Classes;

public sealed class ClassStatusRulesTests
{
    private static readonly DateTime Start = new(2027, 2, 1);
    private static readonly DateTime End = new(2027, 3, 11);

    [Theory]
    [InlineData(2027, 1, 31, ClassStatusRules.NotStarted)] // trước ngày bắt đầu
    [InlineData(2027, 2, 1, ClassStatusRules.Ongoing)]     // đúng ngày bắt đầu → tự mở
    [InlineData(2027, 2, 20, ClassStatusRules.Ongoing)]
    [InlineData(2027, 3, 11, ClassStatusRules.Ongoing)]    // ngày học cuối vẫn đang học
    [InlineData(2027, 3, 12, ClassStatusRules.Closed)]     // hết ngày cuối → tự đóng
    public void Compute_FollowsStartAndEndDates(int year, int month, int day, int expected)
    {
        Assert.Equal(expected, ClassStatusRules.Compute(Start, End, new DateTime(year, month, day), storedStatus: 0));
    }

    [Fact]
    public void Compute_IgnoresTimeOfDay()
    {
        Assert.Equal(ClassStatusRules.Ongoing, ClassStatusRules.Compute(Start, End, End.AddHours(23), storedStatus: 0));
    }

    [Fact]
    public void Compute_MissingDates_KeepsStoredStatus()
    {
        Assert.Equal(2, ClassStatusRules.Compute(null, End, Start, storedStatus: 2));
        Assert.Equal(1, ClassStatusRules.Compute(Start, null, Start, storedStatus: 1));
    }

    [Theory]
    [InlineData(1, "2027.1")]
    [InlineData(6, "2027.1")]
    [InlineData(7, "2027.2")]
    [InlineData(12, "2027.2")]
    public void SemesterOf_FirstHalfIsDot1_SecondHalfIsDot2(int month, string expected)
    {
        Assert.Equal(expected, ClassStatusRules.SemesterOf(new DateTime(2027, month, 15)));
    }
}
