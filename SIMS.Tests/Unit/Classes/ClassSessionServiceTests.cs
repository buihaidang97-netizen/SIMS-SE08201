using Microsoft.Extensions.Logging.Abstractions;
using SIMS.Models;
using SIMS.Services;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Unit.Classes;

public sealed class ClassSessionServiceTests
{
    // "Hôm nay" cố định: Thứ 2, 07/12/2026.
    private static readonly DateTime Today = new(2026, 12, 7);

    private readonly FakeClassRepository _repo = new();
    private readonly FakeAnnouncementService _announcements = new();
    private readonly ClassSessionService _service;

    public ClassSessionServiceTests()
    {
        _service = new ClassSessionService(_repo, _repo, new RescheduleNotifier(_announcements, NullLogger<RescheduleNotifier>.Instance),
            new FixedTimeProvider(new DateTimeOffset(Today.AddHours(9), TimeSpan.Zero)));
    }

    private ClassRoom ExistingClass(int? teacherId = 100) => _repo.SeedClass("SE1801", teacherId, Today.AddDays(10), slot: 1, roomId: 1);

    private ClassRoom ClassWithDates(string code, DateTime start, DateTime end, int stored)
    {
        var c = _repo.SeedClass(code, null, start, 1, 2, status: stored);
        c.StartDate = start;
        c.EndDate = end;
        return c;
    }

    // ---------- Đổi lịch ----------

    private int SessionOf(ClassRoom c) => _repo.Sessions.First(s => s.ClassId == c.ClassId).SessionId;

    private static RescheduleRequest Move(int sessionId, DateTime? date = null, int slot = 3, int roomId = 2, string reason = "Bảo trì / điều chuyển phòng học") =>
        new(sessionId, date ?? Today.AddDays(11), slot, roomId, reason);

    [Fact]
    public async Task Reschedule_Valid_UpdatesSessionAndNotifiesStudentsOfClass()
    {
        var c = ExistingClass();
        var sessionId = SessionOf(c);

        var result = await _service.RescheduleAsync(actorUserId: 1, Move(sessionId));

        Assert.Equal(ClassResult.Success, result.Result);
        Assert.True(result.NotificationSent);
        var s = _repo.Sessions.Single(x => x.SessionId == sessionId);
        Assert.Equal((Today.AddDays(11), 3, (int?)2, "P102"), (s.Date, s.SlotNumber!.Value, s.RoomId, s.Room));
        Assert.Equal((1, true, "Class", (int?)c.ClassId), (_announcements.LastActor!.Value, _announcements.LastAdmin!.Value, _announcements.LastForm!.Audience, _announcements.LastForm.TargetId));
        Assert.Contains("SE1801", _announcements.LastForm.Title);
        Assert.Contains("18/12/2026", _announcements.LastForm.Body);
        Assert.Contains("Bảo trì", _announcements.LastForm.Body);
    }

    // Ngày lớp do service tính lại: lớp có 3 buổi (Today+10, +17, +24).
    private (ClassRoom Class, int First, int Middle, int Last) ClassWithThreeSessions()
    {
        var c = ExistingClass();
        _repo.Sessions.Add(new ClassSession { SessionId = 101, ClassId = c.ClassId, Date = Today.AddDays(17), SlotNumber = 1, RoomId = 1, Room = "P101" });
        _repo.Sessions.Add(new ClassSession { SessionId = 102, ClassId = c.ClassId, Date = Today.AddDays(24), SlotNumber = 1, RoomId = 1, Room = "P101" });
        c.StartDate = Today.AddDays(10);
        c.EndDate = Today.AddDays(24);
        return (c, SessionOf(c), 101, 102);
    }

    [Fact]
    public async Task Reschedule_FirstSessionMovedEarlier_UpdatesClassStartDate()
    {
        var (c, first, _, _) = ClassWithThreeSessions();

        await _service.RescheduleAsync(1, Move(first, Today.AddDays(8), slot: 3, roomId: 2));

        Assert.Equal((Today.AddDays(8), Today.AddDays(24)), (c.StartDate!.Value, c.EndDate!.Value));
    }

    [Fact]
    public async Task Reschedule_LastSessionMovedLater_UpdatesClassEndDate()
    {
        var (c, _, _, last) = ClassWithThreeSessions();

        await _service.RescheduleAsync(1, Move(last, Today.AddDays(31), slot: 3, roomId: 2));

        Assert.Equal((Today.AddDays(10), Today.AddDays(31)), (c.StartDate!.Value, c.EndDate!.Value));
    }

    [Fact]
    public async Task Reschedule_MiddleSessionMovedInsideRange_KeepsClassDates()
    {
        var (c, _, middle, _) = ClassWithThreeSessions();

        await _service.RescheduleAsync(1, Move(middle, Today.AddDays(20), slot: 3, roomId: 2));

        Assert.Equal((Today.AddDays(10), Today.AddDays(24)), (c.StartDate!.Value, c.EndDate!.Value));
    }

    [Fact]
    public async Task Reschedule_LastSessionMovedEarlier_ShrinksClassEndDate()
    {
        var (c, _, _, last) = ClassWithThreeSessions();

        await _service.RescheduleAsync(1, Move(last, Today.AddDays(12), slot: 3, roomId: 2));

        Assert.Equal((Today.AddDays(10), Today.AddDays(17)), (c.StartDate!.Value, c.EndDate!.Value));
    }

    [Fact]
    public async Task Reschedule_UnknownSession_ReturnsNotFound()
    {
        Assert.Equal(ClassResult.NotFound, (await _service.RescheduleAsync(1, Move(999))).Result);
    }

    [Fact]
    public async Task Reschedule_SessionWithAttendance_IsLocked()
    {
        var c = ExistingClass();
        _repo.SessionsWithAttendance.Add(SessionOf(c));

        var result = await _service.RescheduleAsync(1, Move(SessionOf(c)));

        Assert.Equal(ClassResult.SessionLocked, result.Result);
        Assert.Equal(0, _repo.RescheduleCalls);
        Assert.Equal(0, _announcements.SendCalls);
    }

    [Fact]
    public async Task Reschedule_ClassPastLastSession_IsLockedByDate()
    {
        var c = ClassWithDates("OLD01", Today.AddDays(-30), Today.AddDays(-1), stored: 1);

        Assert.Equal(ClassResult.SessionLocked, (await _service.RescheduleAsync(1, Move(SessionOf(c)))).Result);
        Assert.Equal(0, _repo.RescheduleCalls);
    }

    [Theory]
    [InlineData(3, 2, "  ")]   // thiếu lý do
    [InlineData(7, 2, "Lý do")] // ca không tồn tại
    [InlineData(3, 99, "Lý do")] // phòng không tồn tại
    public async Task Reschedule_MissingOrUnknownInput_IsInvalidSchedule(int slot, int roomId, string reason)
    {
        var c = ExistingClass();

        var result = await _service.RescheduleAsync(1, Move(SessionOf(c), slot: slot, roomId: roomId, reason: reason));

        Assert.Equal(ClassResult.InvalidSchedule, result.Result);
        Assert.Equal(0, _repo.RescheduleCalls);
    }

    [Fact]
    public async Task Reschedule_KeepSamePlace_DoesNotConflictWithItself()
    {
        var c = ExistingClass();

        var result = await _service.RescheduleAsync(1, Move(SessionOf(c), Today.AddDays(10), slot: 1, roomId: 1));

        Assert.Equal(ClassResult.Success, result.Result);
    }

    [Fact]
    public async Task Reschedule_IntoRoomUsedByOtherClass_ReturnsConflict_AndKeepsOldSchedule()
    {
        var c = ExistingClass();
        _repo.SeedClass("CLS30", teacherId: 101, Today.AddDays(11), slot: 3, roomId: 2);

        var result = await _service.RescheduleAsync(1, Move(SessionOf(c)));

        Assert.Equal(ClassResult.ScheduleConflict, result.Result);
        Assert.Equal("CLS30", Assert.Single(result.ConflictList).ClassCode);
        Assert.Equal(0, _repo.RescheduleCalls);
        Assert.Equal(0, _announcements.SendCalls);
    }

    [Fact]
    public async Task Reschedule_NotificationRejected_StillReschedules()
    {
        var c = ExistingClass();
        _announcements.NextCode = NotificationResultCode.NotFound; // vd lớp chưa có SV

        var result = await _service.RescheduleAsync(1, Move(SessionOf(c)));

        Assert.Equal(ClassResult.Success, result.Result);
        Assert.False(result.NotificationSent);
        Assert.Equal(1, _repo.RescheduleCalls);
    }

    [Fact]
    public async Task Reschedule_NotificationThrows_StillReschedules()
    {
        var c = ExistingClass();
        _announcements.Throw = true;

        var result = await _service.RescheduleAsync(1, Move(SessionOf(c)));

        Assert.Equal(ClassResult.Success, result.Result);
        Assert.False(result.NotificationSent);
    }
}
