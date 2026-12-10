using Microsoft.Extensions.Logging.Abstractions;
using SIMS.Models;
using SIMS.Services;
using SIMS.SimsDB.Entities;

namespace SIMS.Tests.Unit.Classes;

public sealed class ClassServiceTests
{
    // "Hôm nay" cố định: Thứ 2, 07/12/2026.
    private static readonly DateTime Today = new(2026, 12, 7);
    private static readonly DateTime Thursday = Today.AddDays(3);

    private readonly FakeClassRepository _repo = new();
    private readonly FakeAnnouncementService _announcements = new();
    private readonly ClassService _service;

    public ClassServiceTests()
    {
        _service = new ClassService(_repo, _announcements, new FixedTimeProvider(new DateTimeOffset(Today.AddHours(9), TimeSpan.Zero)),
            NullLogger<ClassService>.Instance);
    }

    private static ClassRoom Info(string code = "SE1801", int majorId = 1, int subjectId = 10, int? teacherId = 100, int capacity = 30) =>
        new() { Code = code, Name = "Lớp Web", MajorId = majorId, SubjectId = subjectId, TeacherId = teacherId, Capacity = capacity, Semester = " 2026.1 ", Status = 0 };

    private static SchedulePick Pick(DayOfWeek day, int slot) => new() { Day = day, SlotNumber = slot };

    private static ClassScheduleRequest Schedule(int total = 4, int roomId = 1, params SchedulePick[] picks) =>
        new(Today, total, roomId, picks.Length == 0 ? [Pick(DayOfWeek.Thursday, 2)] : picks);

    // ---------- Đọc dữ liệu ----------

    [Fact]
    public async Task GetAll_PassesTodayFromClockToRepository()
    {
        await _service.GetAllAsync();

        Assert.Equal(Today, _repo.LastListToday);
    }

    [Theory]
    [InlineData(-1)]   // đến trước từ
    [InlineData(401)]  // khoảng quá rộng
    public async Task GetBusy_InvalidRange_ReturnsEmptyWithoutQuerying(int days)
    {
        Assert.Empty(await _service.GetBusyAsync(1, 100, Today, Today.AddDays(days)));
        Assert.Equal(0, _repo.BusyCalls);
    }

    [Fact]
    public async Task GetBusy_ValidRange_ReturnsBusyCellsOfOtherClasses()
    {
        _repo.SeedClass("CLS01", teacherId: 101, Thursday, slot: 2, roomId: 1);

        var busy = await _service.GetBusyAsync(1, null, Today, Today.AddDays(6));

        var cell = Assert.Single(busy);
        Assert.Equal((Thursday, 2, "CLS01", "Trùng phòng"), (cell.Date, cell.SlotNumber, cell.ClassCode, cell.Reason));
    }

    // ---------- Mở lớp ----------

    [Fact]
    public async Task Create_Valid_GeneratesSessionsWithBothScheduleColumns()
    {
        var info = Info(code: " se1801 ");

        var result = await _service.CreateAsync(info, Schedule(total: 4));

        Assert.Equal(ClassResult.Success, result.Result);
        Assert.Equal(1, _repo.AddCalls);
        Assert.Equal(("SE1801", 1), (info.Code, info.MajorId));
        Assert.Equal((Thursday, Thursday.AddDays(21), 4), (info.StartDate!.Value, info.EndDate!.Value, info.TotalSessions));
        Assert.Equal(4, _repo.LastAddedSessions.Count);
        Assert.All(_repo.LastAddedSessions, s =>
        {
            Assert.Equal((20, 2, (int?)1, "P101"), (s.SlotId!.Value, s.SlotNumber!.Value, s.RoomId, s.Room));
            Assert.Equal((new TimeOnly(8, 0), new TimeOnly(9, 30)), (s.StartTime!.Value, s.EndTime!.Value));
        });
        Assert.Equal("Buổi 4", _repo.LastAddedSessions[^1].Topic);
    }

    [Fact]
    public async Task Create_WithoutTeacher_IsAllowed()
    {
        Assert.Equal(ClassResult.Success, (await _service.CreateAsync(Info(teacherId: null), Schedule())).Result);
    }

    [Fact]
    public async Task Create_DuplicateCodeIgnoringCase_IsRejected()
    {
        _repo.SeedClass("SE1801", null, Today.AddDays(30), 1, 2);

        var result = await _service.CreateAsync(Info(code: "se1801"), Schedule());

        Assert.Equal(ClassResult.DuplicateCode, result.Result);
        Assert.Equal(0, _repo.AddCalls);
    }

    [Theory]
    [InlineData(99, 10, ClassResult.MajorNotFound)]
    [InlineData(1, 999, ClassResult.SubjectNotFound)]
    [InlineData(1, 20, ClassResult.SubjectNotInMajor)] // môn 20 thuộc ngành 2
    public async Task Create_MajorThenSubjectRules(int majorId, int subjectId, ClassResult expected)
    {
        var result = await _service.CreateAsync(Info(majorId: majorId, subjectId: subjectId), Schedule());

        Assert.Equal(expected, result.Result);
        Assert.Equal(0, _repo.AddCalls);
    }

    [Theory]
    [InlineData(999)] // không tồn tại
    [InlineData(200)] // là sinh viên
    [InlineData(102)] // GV không Active
    public async Task Create_InvalidTeacher_IsRejected(int teacherId)
    {
        var result = await _service.CreateAsync(Info(teacherId: teacherId), Schedule());

        Assert.Equal(ClassResult.InvalidTeacher, result.Result);
        Assert.Equal(0, _repo.AddCalls);
    }

    [Fact]
    public async Task Create_UnknownRoom_IsInvalidSchedule()
    {
        Assert.Equal(ClassResult.InvalidSchedule, (await _service.CreateAsync(Info(), Schedule(roomId: 999))).Result);
        Assert.Equal(0, _repo.AddCalls);
    }

    [Fact]
    public async Task Create_NoPicksOrDuplicatePicks_IsInvalidSchedule()
    {
        var none = new ClassScheduleRequest(Today, 4, 1, []);
        var duplicate = Schedule(4, 1, Pick(DayOfWeek.Monday, 1), Pick(DayOfWeek.Monday, 1));

        Assert.Equal(ClassResult.InvalidSchedule, (await _service.CreateAsync(Info(), none)).Result);
        Assert.Equal(ClassResult.InvalidSchedule, (await _service.CreateAsync(Info(code: "X2"), duplicate)).Result);
        Assert.Equal(0, _repo.AddCalls);
    }

    [Fact]
    public async Task Create_SlotMissingInDatabase_IsInvalidSchedule()
    {
        _repo.Slots.RemoveAll(s => s.SlotNumber == 6);

        var result = await _service.CreateAsync(Info(), Schedule(4, 1, Pick(DayOfWeek.Friday, 6)));

        Assert.Equal(ClassResult.InvalidSchedule, result.Result);
    }

    [Fact]
    public async Task Create_RoomBusyInAWeek_ReturnsConflictList_AndSavesNothing()
    {
        _repo.SeedClass("CLS09", teacherId: 101, Thursday.AddDays(14), slot: 2, roomId: 1);

        var result = await _service.CreateAsync(Info(), Schedule(total: 4));

        Assert.Equal(ClassResult.ScheduleConflict, result.Result);
        var conflict = Assert.Single(result.ConflictList);
        Assert.Equal((Thursday.AddDays(14), "CLS09", "Trùng phòng"), (conflict.Date, conflict.ClassCode, conflict.Reason));
        Assert.Equal(0, _repo.AddCalls);
    }

    [Fact]
    public async Task Create_ConflictConfirmedByUser_CreatesClass_AndReturnsConflictList()
    {
        _repo.SeedClass("CLS09", teacherId: 101, Thursday.AddDays(14), slot: 2, roomId: 1);
        var schedule = Schedule(total: 4) with { AllowConflicts = true };

        var result = await _service.CreateAsync(Info(), schedule);

        Assert.Equal(ClassResult.Success, result.Result);
        Assert.Equal(1, _repo.AddCalls);
        Assert.Equal(4, _repo.LastAddedSessions.Count);
        Assert.Equal("CLS09", Assert.Single(result.ConflictList).ClassCode);
    }

    [Fact]
    public async Task Create_TeacherBusyInAnotherRoom_ReturnsTeacherConflict()
    {
        _repo.SeedClass("CLS10", teacherId: 100, Thursday, slot: 2, roomId: 2);

        var result = await _service.CreateAsync(Info(teacherId: 100), Schedule(total: 2));

        Assert.Equal("Trùng giảng viên", Assert.Single(result.ConflictList).Reason);
    }

    [Fact]
    public async Task Create_OtherClassSameDayDifferentSlot_IsNotConflict()
    {
        _repo.SeedClass("CLS11", teacherId: 100, Thursday, slot: 3, roomId: 1);

        Assert.Equal(ClassResult.Success, (await _service.CreateAsync(Info(), Schedule(total: 2))).Result);
    }

    [Theory]
    [InlineData(1, 60)] // P101 ghi 60 chỗ
    [InlineData(2, 40)] // phòng không ghi sức chứa → mặc định 40
    public async Task Create_CapacityTakenFromRoom_IgnoringFormValue(int roomId, int expected)
    {
        var info = Info(capacity: 999);

        await _service.CreateAsync(info, Schedule(roomId: roomId));

        Assert.Equal(expected, info.Capacity);
    }

    [Fact]
    public async Task Create_SemesterIsLeftNull_EvenIfSubmitted()
    {
        var info = Info(); // Info() gửi kèm học kỳ " 2026.1 "

        await _service.CreateAsync(info, Schedule());

        Assert.Null(info.Semester);
    }

    [Fact]
    public async Task Create_StatusIsComputedFromDates()
    {
        var future = Info(code: "F1");
        var ongoing = Info(code: "O1");

        await _service.CreateAsync(future, Schedule(total: 2));                                                   // buổi đầu Thứ 5 tới
        await _service.CreateAsync(ongoing, new ClassScheduleRequest(Today, 3, 2, [Pick(DayOfWeek.Monday, 1)])); // buổi đầu hôm nay

        Assert.Equal(0, future.Status);
        Assert.Equal(1, ongoing.Status);
    }

    // ---------- Trạng thái tự tính khi đọc ----------

    private ClassRoom ClassWithDates(string code, DateTime start, DateTime end, int stored)
    {
        var c = _repo.SeedClass(code, null, start, 1, 2, status: stored);
        c.StartDate = start;
        c.EndDate = end;
        return c;
    }

    [Fact]
    public async Task GetAll_StatusFollowsTodayNotStoredValue()
    {
        ClassWithDates("FUT", Today.AddDays(1), Today.AddDays(30), stored: 2);
        ClassWithDates("NOW", Today.AddDays(-5), Today.AddDays(5), stored: 0);
        ClassWithDates("OLD", Today.AddDays(-30), Today.AddDays(-1), stored: 1);

        var list = await _service.GetAllAsync();

        Assert.Equal((0, 1, 2), (list.Single(c => c.Code == "FUT").Status, list.Single(c => c.Code == "NOW").Status, list.Single(c => c.Code == "OLD").Status));
    }

    [Fact]
    public async Task GetDetail_StatusFollowsDates_AndUnknownIdReturnsNull()
    {
        var c = ClassWithDates("OLD", Today.AddDays(-30), Today.AddDays(-1), stored: 0);

        Assert.Equal(2, (await _service.GetDetailAsync(c.ClassId))!.Status);
        Assert.Null(await _service.GetDetailAsync(999));
    }

    // ---------- Sửa ----------

    private ClassRoom ExistingClass(int? teacherId = 100) => _repo.SeedClass("SE1801", teacherId, Today.AddDays(10), slot: 1, roomId: 1);

    private static ClassRoom EditOf(ClassRoom c, Action<ClassRoom>? change = null)
    {
        var copy = new ClassRoom { ClassId = c.ClassId, Code = c.Code, Name = c.Name, MajorId = c.MajorId, SubjectId = c.SubjectId, TeacherId = c.TeacherId, Capacity = c.Capacity, Semester = c.Semester, Status = c.Status };
        change?.Invoke(copy);
        return copy;
    }

    [Fact]
    public async Task Update_Valid_CopiesInfoFields()
    {
        var c = ExistingClass();

        var result = await _service.UpdateAsync(EditOf(c, x => { x.Name = " Lớp mới "; x.Capacity = 45; x.Semester = " 2027.1 "; x.MajorId = 2; x.SubjectId = 20; }));

        Assert.Equal(ClassResult.Success, result.Result);
        Assert.Equal(1, _repo.UpdateCalls);
        Assert.Equal(("Lớp mới", 45, "2027.1", 2, 20), (c.Name, c.Capacity, c.Semester, c.MajorId!.Value, c.SubjectId));
    }

    [Fact]
    public async Task Update_IgnoresSubmittedStatus_RecomputesFromDates_AndBlankSemesterBecomesNull()
    {
        var c = ClassWithDates("SE1801", Today.AddDays(-30), Today.AddDays(-1), stored: 0);
        c.Semester = "2026.2";

        await _service.UpdateAsync(EditOf(c, x => { x.Status = 0; x.Semester = "  "; }));

        Assert.Equal((2, (string?)null), (c.Status, c.Semester));
    }

    [Fact]
    public async Task Update_UnknownId_ReturnsNotFound()
    {
        Assert.Equal(ClassResult.NotFound, (await _service.UpdateAsync(Info())).Result);
    }

    [Fact]
    public async Task Update_CapacityBelowActiveStudents_IsRejected()
    {
        var c = ExistingClass();
        _repo.ActiveStudents[c.ClassId] = 25;

        var result = await _service.UpdateAsync(EditOf(c, x => x.Capacity = 24));

        Assert.Equal(ClassResult.CapacityBelowEnrolled, result.Result);
        Assert.Equal(0, _repo.UpdateCalls);
    }

    [Fact]
    public async Task Update_SubjectNotInChosenMajor_IsRejected()
    {
        var c = ExistingClass();

        Assert.Equal(ClassResult.SubjectNotInMajor, (await _service.UpdateAsync(EditOf(c, x => x.SubjectId = 20))).Result);
    }

    [Fact]
    public async Task Update_NewTeacherBusyOnUpcomingSession_IsRejected()
    {
        var c = ExistingClass(teacherId: 100);
        _repo.SeedClass("CLS20", teacherId: 101, Today.AddDays(10), slot: 1, roomId: 2);

        var result = await _service.UpdateAsync(EditOf(c, x => x.TeacherId = 101));

        Assert.Equal(ClassResult.ScheduleConflict, result.Result);
        Assert.Equal("CLS20", Assert.Single(result.ConflictList).ClassCode);
        Assert.Equal(0, _repo.UpdateCalls);
    }

    [Fact]
    public async Task Update_NewTeacherBusyOnlyOnPastSession_IsAllowed()
    {
        var c = _repo.SeedClass("SE1801", 100, Today.AddDays(-7), slot: 1, roomId: 1);
        _repo.SeedClass("CLS21", teacherId: 101, Today.AddDays(-7), slot: 1, roomId: 2);

        Assert.Equal(ClassResult.Success, (await _service.UpdateAsync(EditOf(c, x => x.TeacherId = 101))).Result);
    }

    [Fact]
    public async Task Update_SameTeacher_SkipsConflictCheck()
    {
        var c = ExistingClass();
        var before = _repo.BusyCalls;

        await _service.UpdateAsync(EditOf(c, x => x.Name = "Đổi tên"));

        Assert.Equal(before, _repo.BusyCalls);
    }

    // ---------- Xóa ----------

    [Fact]
    public async Task Delete_ClassWithoutData_DeletesClassAndSessions()
    {
        var c = ExistingClass();

        Assert.Equal(ClassResult.Success, await _service.DeleteAsync(c.ClassId));
        Assert.Equal(1, _repo.DeleteCalls);
        Assert.DoesNotContain(_repo.Sessions, s => s.ClassId == c.ClassId);
    }

    [Fact]
    public async Task Delete_ClassWithRelatedData_ReturnsInUse_AndDoesNotDelete()
    {
        var c = ExistingClass();
        _repo.ClassesWithData.Add(c.ClassId);

        Assert.Equal(ClassResult.InUse, await _service.DeleteAsync(c.ClassId));
        Assert.Equal(0, _repo.DeleteCalls);
    }

    [Fact]
    public async Task Delete_UnknownId_ReturnsNotFound()
    {
        Assert.Equal(ClassResult.NotFound, await _service.DeleteAsync(999));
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
