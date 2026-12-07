using SIMS.Models;
using SIMS.Services;

namespace SIMS.Tests.Unit.Classes;

public sealed class ClassScheduleGeneratorTests
{
    // 2026-12-07 là Thứ 2.
    private static readonly DateTime Monday = new(2026, 12, 7);

    private static SchedulePick Pick(DayOfWeek day, int slot) => new() { Day = day, SlotNumber = slot };

    [Fact]
    public void OnePickFifteenSessions_FillsSameCellForFifteenWeeks()
    {
        var sessions = ClassScheduleGenerator.Generate(Monday, [Pick(DayOfWeek.Thursday, 2)], 15);

        Assert.Equal(15, sessions.Count);
        Assert.All(sessions, s => Assert.Equal((DayOfWeek.Thursday, 2), (s.Date.DayOfWeek, s.SlotNumber)));
        Assert.Equal(new DateTime(2026, 12, 10), sessions[0].Date);
        Assert.Equal(new DateTime(2026, 12, 10).AddDays(7 * 14), sessions[^1].Date);
    }

    [Fact]
    public void TwoPicksFifteenSessions_TakesSevenAndAHalfWeeks()
    {
        var sessions = ClassScheduleGenerator.Generate(Monday, [Pick(DayOfWeek.Thursday, 2), Pick(DayOfWeek.Monday, 1)], 15);

        Assert.Equal(15, sessions.Count);
        Assert.Equal(new PlannedSession(Monday, 1), sessions[0]);
        Assert.Equal(new PlannedSession(Monday.AddDays(3), 2), sessions[1]);
        // 7 tuần đủ 14 buổi, buổi 15 là Thứ 2 của tuần thứ 8.
        Assert.Equal(new PlannedSession(Monday.AddDays(7 * 7), 1), sessions[^1]);
    }

    [Fact]
    public void TwoSlotsSameDay_OrderedBySlotWithinDay()
    {
        var sessions = ClassScheduleGenerator.Generate(Monday, [Pick(DayOfWeek.Monday, 4), Pick(DayOfWeek.Monday, 2)], 3);

        Assert.Equal(
            new[] { new PlannedSession(Monday, 2), new PlannedSession(Monday, 4), new PlannedSession(Monday.AddDays(7), 2) },
            sessions);
    }

    [Fact]
    public void PickBeforeStartDayInFirstWeek_StartsNextWeek()
    {
        var wednesday = Monday.AddDays(2);

        var sessions = ClassScheduleGenerator.Generate(wednesday, [Pick(DayOfWeek.Monday, 1)], 2);

        Assert.Equal(new DateTime(2026, 12, 14), sessions[0].Date);
    }

    [Fact]
    public void StartDayItself_IsIncludedWhenPicked()
    {
        var sessions = ClassScheduleGenerator.Generate(Monday, [Pick(DayOfWeek.Monday, 6)], 1);

        Assert.Equal(new PlannedSession(Monday, 6), Assert.Single(sessions));
    }

    [Fact]
    public void Schedule_CrossesMonthAndYear()
    {
        var sessions = ClassScheduleGenerator.Generate(new DateTime(2026, 12, 28), [Pick(DayOfWeek.Monday, 1)], 2);

        Assert.Equal(new DateTime(2027, 1, 4), sessions[1].Date);
    }

    [Fact]
    public void StartDateTimePart_IsIgnored()
    {
        var sessions = ClassScheduleGenerator.Generate(Monday.AddHours(15), [Pick(DayOfWeek.Monday, 1)], 1);

        Assert.Equal(Monday, sessions[0].Date);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(201)]
    public void TotalSessionsOutOfRange_IsInvalid(int total)
    {
        Assert.False(ClassScheduleGenerator.IsValid([Pick(DayOfWeek.Monday, 1)], total));
        Assert.Throws<ArgumentException>(() => ClassScheduleGenerator.Generate(Monday, [Pick(DayOfWeek.Monday, 1)], total));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void SlotOutsideOneToSix_IsInvalid(int slot)
    {
        Assert.False(ClassScheduleGenerator.IsValid([Pick(DayOfWeek.Monday, slot)], 5));
    }

    [Fact]
    public void NoPickOrDuplicatePick_IsInvalid()
    {
        Assert.False(ClassScheduleGenerator.IsValid([], 5));
        Assert.False(ClassScheduleGenerator.IsValid([Pick(DayOfWeek.Monday, 1), Pick(DayOfWeek.Monday, 1)], 5));
    }
}
