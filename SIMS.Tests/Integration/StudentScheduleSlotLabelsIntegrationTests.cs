using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes;

namespace SIMS.Tests.Integration;

public sealed partial class PrototypeScreensIntegrationTests
{
    [Fact]
    public async Task ScheduleSlotLabels_UseConfiguredTimesForAllSixRowsIncludingEmptyWeek()
    {
        var data = await SeedAsync();
        await SeedScheduleSlotsAsync();
        await using (var db = _fixture.CreateContext())
        {
            var session = (await db.ClassSessions.FindAsync(data.Data.Class.SessionId))!;
            session.StartTime = new(9, 45);
            session.EndTime = new(11, 45);
            await db.SaveChangesAsync();
        }
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        await LoginAsync(client, data.Data.StudentEmail);

        var current = await client.GetStringAsync("/Student/Schedule?week=2026-11-30");
        var expected = new[] { "07:30 – 09:30", "09:45 – 11:45", "12:30 – 14:30", "14:45 – 16:45", "17:00 – 19:00", "19:15 – 21:15" };
        var labels = ScheduleSlotLabels(current);
        Assert.Equal(6, labels.Count);
        for (var index = 0; index < expected.Length; index++) Assert.Equal(expected[index], labels[index + 1]);
        Assert.Contains("09:45 – 11:45", Assert.Single(ScheduleCardTimes(current)));

        var empty = await client.GetStringAsync("/Student/Schedule?week=2027-01-04");
        Assert.Contains("Không có buổi học trong tuần này", WebUtility.HtmlDecode(empty));
        Assert.Equal(labels.OrderBy(item => item.Key), ScheduleSlotLabels(empty).OrderBy(item => item.Key));
        Assert.Empty(ScheduleCardTimes(empty));
    }

    [Fact]
    public async Task ScheduleSlotLabels_PreserveSessionTimesWhenConfigurationHasChanged()
    {
        var data = await SeedAsync();
        await SeedScheduleSlotsAsync();
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        await LoginAsync(client, data.Data.StudentEmail);

        var current = await client.GetStringAsync("/Student/Schedule?week=2026-11-30");
        Assert.Equal("09:25 – 11:25", ScheduleSlotLabels(current)[2]);
        Assert.Contains("09:25 – 11:25", Assert.Single(ScheduleCardTimes(current)));
        var empty = await client.GetStringAsync("/Student/Schedule?week=2027-01-04");
        Assert.Equal("09:45 – 11:45", ScheduleSlotLabels(empty)[2]);
    }

    [Fact]
    public async Task ScheduleSlotLabels_MixedTimesInOneSlot_ShowEachSessionsOwnTimes()
    {
        var data = await SeedAsync();
        await SeedScheduleSlotsAsync();
        await using (var db = _fixture.CreateContext())
        {
            db.ClassSessions.Add(new ClassSession
            {
                ClassId = data.Data.Class.ClassId, Date = new(2026, 12, 6), SlotNumber = 2,
                StartTime = new(9, 45), EndTime = new(11, 45), Room = "P202"
            });
            await db.SaveChangesAsync();
        }
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        await LoginAsync(client, data.Data.StudentEmail);

        var html = await client.GetStringAsync("/Student/Schedule?week=2026-11-30");
        Assert.Equal("Giờ theo từng buổi", ScheduleSlotLabels(html)[2]);
        var cards = ScheduleCardTimes(html);
        Assert.Equal(2, cards.Count);
        Assert.Contains(cards, item => item.Contains("09:25 – 11:25"));
        Assert.Contains(cards, item => item.Contains("09:45 – 11:45"));
    }

    [Fact]
    public async Task ScheduleSlotLabels_MissingConfiguration_UsesOwnSessionTimesWithoutInventingDefaults()
    {
        var data = await SeedAsync();
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        await LoginAsync(client, data.Data.StudentEmail);

        var html = await client.GetStringAsync("/Student/Schedule?week=2026-11-30");
        var labels = ScheduleSlotLabels(html);
        Assert.Equal(6, labels.Count);
        Assert.Equal("09:25 – 11:25", labels[2]);
        Assert.Equal("Chưa có giờ học", labels[1]);
        var empty = await client.GetStringAsync("/Student/Schedule?week=2027-01-04");
        Assert.All(ScheduleSlotLabels(empty).Values, label => Assert.Equal("Chưa có giờ học", label));
    }

    private async Task SeedScheduleSlotsAsync()
    {
        await using var db = _fixture.CreateContext();
        var times = new (TimeOnly Start, TimeOnly End)[]
        {
            (new(7, 30), new(9, 30)), (new(9, 45), new(11, 45)), (new(12, 30), new(14, 30)),
            (new(14, 45), new(16, 45)), (new(17, 0), new(19, 0)), (new(19, 15), new(21, 15))
        };
        db.Slots.AddRange(times.Select((time, index) => new Slot
        { SlotNumber = index + 1, StartTime = time.Start, EndTime = time.End, Label = $"Ca {index + 1}" }));
        await db.SaveChangesAsync();
    }

    private static Dictionary<int, string> ScheduleSlotLabels(string html)
        => Regex.Matches(WebUtility.HtmlDecode(html), "<th scope=\"row\">Ca (\\d+)<small>([^<]+)</small>")
            .ToDictionary(match => int.Parse(match.Groups[1].Value), match => match.Groups[2].Value);

    private static IReadOnlyList<string> ScheduleCardTimes(string html)
        => Regex.Matches(WebUtility.HtmlDecode(html), "<small class=\"prototype-session-time\">.*?</small>", RegexOptions.Singleline)
            .Select(match => match.Value).ToArray();
}
