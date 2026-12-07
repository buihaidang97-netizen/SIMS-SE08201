using SIMS.Models;
using SIMS.Services;
using SIMS.Tests.Fakes;
using SIMS.Tests.Unit.Classes;

namespace SIMS.Tests.Unit.Attendance;

/// <summary>
/// Quy tắc (HIẾU thêm vào AttendanceService của Ngọc): buổi học chưa tới giờ bắt đầu ca thì chưa được điểm danh.
/// Buổi 101 của lớp 10 (GV 5): ngày 04/12/2026, Ca 2 bắt đầu 09:25 giờ Việt Nam.
/// </summary>
public sealed class AttendanceSessionNotStartedRuleTests
{
    private const int Teacher = 5, ClassId = 10, SessionId = 101;
    private static readonly TimeSpan Vietnam = TimeSpan.FromHours(7);
    private readonly FakeAttendanceRepository _repo = new();

    public AttendanceSessionNotStartedRuleTests()
    {
        _repo.Sessions[0] = _repo.Sessions[0] with { SlotNumber = 2, StartTime = new(9, 25), EndTime = new(11, 25) };
    }

    private AttendanceService ServiceAt(int day, int hour, int minute) =>
        new(_repo, new FixedTimeProvider(new DateTimeOffset(2026, 12, day, hour, minute, 0, Vietnam)));

    private static SaveAttendanceRequest AllPresent(int sessionId = SessionId) =>
        new(ClassId, sessionId, [new(21, "P", null), new(22, "P", null), new(23, "P", null)]);

    [Fact]
    public async Task Save_BeforeSlotStarts_IsRejectedWithOpeningTime_AndNothingWritten()
    {
        var result = await ServiceAt(4, 9, 24).SaveAsync(Teacher, AllPresent());

        Assert.Equal(AttendanceResultCode.SessionNotStarted, result.Code);
        Assert.Contains("09:25 04/12/2026", Assert.Single(result.Errors).Message);
        Assert.Equal((0, 0), (_repo.Writes, _repo.Commits));
        Assert.Empty(_repo.SavedMarks);
    }

    [Fact]
    public async Task Save_DaysBeforeSession_IsRejected()
    {
        var result = await ServiceAt(1, 10, 0).SaveAsync(Teacher, AllPresent());

        Assert.Equal(AttendanceResultCode.SessionNotStarted, result.Code);
        Assert.Equal(0, _repo.Writes);
    }

    [Theory]
    [InlineData(4, 9, 25)]  // đúng giờ bắt đầu ca
    [InlineData(4, 11, 0)]  // đang diễn ra
    [InlineData(9, 8, 0)]   // buổi đã qua vẫn sửa được
    public async Task Save_FromSlotStartOnwards_IsAllowed(int day, int hour, int minute)
    {
        var result = await ServiceAt(day, hour, minute).SaveAsync(Teacher, AllPresent());

        Assert.True(result.Succeeded);
        Assert.Equal(3, _repo.SavedMarks.Count);
    }

    [Fact]
    public async Task Save_SessionWithoutSlot_OpensAtMidnightOfSessionDate()
    {
        // Buổi 102 (02/12/2026) không có ca.
        Assert.Equal(AttendanceResultCode.SessionNotStarted, (await ServiceAt(1, 23, 59).SaveAsync(Teacher, AllPresent(102))).Code);
        Assert.True((await ServiceAt(2, 0, 0).SaveAsync(Teacher, AllPresent(102))).Succeeded);
    }

    [Fact]
    public async Task GetSessionsAndSheet_ExposeIsOpenForTheUi()
    {
        var service = ServiceAt(4, 8, 0);

        var sessions = (await service.GetSessionsAsync(Teacher, ClassId)).Data!;
        var sheet = (await service.GetSheetAsync(Teacher, ClassId, SessionId)).Data!;

        Assert.False(sessions.Single(s => s.ClassSessionId == SessionId).IsOpen);
        Assert.True(sessions.Single(s => s.ClassSessionId == 102).IsOpen);
        Assert.False(sheet.Session.IsOpen);
        Assert.Equal(new DateTime(2026, 12, 4, 9, 25, 0), sheet.Session.OpensAt);
    }
}
