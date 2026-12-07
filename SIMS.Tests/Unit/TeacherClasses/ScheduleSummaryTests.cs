using SIMS.Services;

namespace SIMS.Tests.Unit.TeacherClasses;

public sealed class ScheduleSummaryTests
{
    // 07/12/2026 là Thứ 2.
    private static readonly DateTime Monday = new(2026, 12, 7);

    [Fact]
    public void Describe_WeeklyPairs_SortedMondayFirstThenSlot()
    {
        var sessions = new (DateTime, int?)[]
        {
            (Monday.AddDays(3), 6), (Monday, 6), (Monday.AddDays(10), 6), (Monday.AddDays(7), 6)
        };

        Assert.Equal("Thứ 2 · Ca 6, Thứ 5 · Ca 6", ScheduleSummary.Describe(sessions));
    }

    [Fact]
    public void Describe_IgnoresSingleRescheduledSession()
    {
        var sessions = new (DateTime, int?)[] { (Monday, 2), (Monday.AddDays(7), 2), (Monday.AddDays(9), 5) };

        Assert.Equal("Thứ 2 · Ca 2", ScheduleSummary.Describe(sessions));
    }

    [Fact]
    public void Describe_OnlySingleSessions_ListsAllIncludingSunday()
    {
        var sessions = new (DateTime, int?)[] { (Monday.AddDays(6), 1), (Monday.AddDays(2), 3) };

        Assert.Equal("Thứ 4 · Ca 3, CN · Ca 1", ScheduleSummary.Describe(sessions));
    }

    [Fact]
    public void Describe_NoSlotOrEmpty_ReturnsEmpty()
    {
        Assert.Equal("", ScheduleSummary.Describe([(Monday, null)]));
        Assert.Equal("", ScheduleSummary.Describe([]));
    }
}
