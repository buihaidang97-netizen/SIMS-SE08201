using Microsoft.Extensions.Logging.Abstractions;
using SIMS.Models;
using SIMS.Services;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Unit.Classes;

public sealed class RescheduleNotifierTests
{
    private readonly FakeAnnouncementService _announcements = new();
    private readonly RescheduleNotifier _notifier;

    public RescheduleNotifierTests()
    {
        _notifier = new RescheduleNotifier(_announcements, NullLogger<RescheduleNotifier>.Instance);
    }

    private static ClassSessionEditDto Session(int? slotNumber = 2, string? roomName = "P101") =>
        new(5, 7, "SE1801", 3, new DateTime(2026, 12, 10), slotNumber, roomName == null ? null : 1, roomName, 1, false);

    private static readonly Slot NewSlot = new() { SlotId = 30, SlotNumber = 3, Label = "Ca 3", StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(10, 30) };
    private static readonly Room NewRoom = new() { RoomId = 2, Name = "P102" };
    private static readonly DateTime NewDate = new(2026, 12, 18);

    [Fact]
    public async Task Notify_SendsClassAnnouncement_WithTitleBodyAndAudience()
    {
        var sent = await _notifier.NotifyAsync(9, Session(), NewDate, NewSlot, NewRoom, "Bảo trì");

        Assert.True(sent);
        Assert.Equal((9, true, "Class", (int?)7), (_announcements.LastActor!.Value, _announcements.LastAdmin!.Value, _announcements.LastForm!.Audience, _announcements.LastForm.TargetId));
        Assert.Equal("Đổi lịch buổi 3 lớp SE1801", _announcements.LastForm.Title);
        Assert.Equal("Buổi 3 của lớp SE1801 chuyển từ 10/12/2026 (Ca 2, phòng P101) sang 18/12/2026 (Ca 3 09:00–10:30, phòng P102). Lý do: Bảo trì.",
            _announcements.LastForm.Body);
    }

    [Fact]
    public async Task Notify_OldScheduleWithoutSlot_ShowsOnlyOldDate()
    {
        await _notifier.NotifyAsync(9, Session(slotNumber: null, roomName: null), NewDate, NewSlot, NewRoom, "Bảo trì");

        Assert.Contains("chuyển từ 10/12/2026 sang 18/12/2026", _announcements.LastForm!.Body);
    }

    [Fact]
    public async Task Notify_OldSlotWithoutRoom_ShowsSlotOnly()
    {
        await _notifier.NotifyAsync(9, Session(roomName: null), NewDate, NewSlot, NewRoom, "Bảo trì");

        Assert.Contains("chuyển từ 10/12/2026 (Ca 2) sang", _announcements.LastForm!.Body);
    }

    [Fact]
    public async Task Notify_AnnouncementRejected_ReturnsFalse()
    {
        _announcements.NextCode = NotificationResultCode.NotFound;

        Assert.False(await _notifier.NotifyAsync(9, Session(), NewDate, NewSlot, NewRoom, "Bảo trì"));
    }

    [Fact]
    public async Task Notify_SendThrows_ReturnsFalse_AndDoesNotPropagate()
    {
        _announcements.Throw = true;

        Assert.False(await _notifier.NotifyAsync(9, Session(), NewDate, NewSlot, NewRoom, "Bảo trì"));
    }
}
