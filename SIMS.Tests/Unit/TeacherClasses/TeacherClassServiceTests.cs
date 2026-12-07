using Microsoft.Extensions.Logging.Abstractions;
using SIMS.Models;
using SIMS.Services;
using SIMS.Tests.Unit.Classes;

namespace SIMS.Tests.Unit.TeacherClasses;

public sealed class TeacherClassServiceTests
{
    // "Hôm nay" cố định: Thứ 2, 07/12/2026.
    private static readonly DateTime Today = new(2026, 12, 7);
    private const int Teacher = 100, OtherTeacher = 200, ClassId = 7;

    private readonly FakeTeacherClassRepository _repo = new();
    private readonly FakeAttendanceService _attendance = new();
    private readonly TeacherClassService _service;

    public TeacherClassServiceTests()
    {
        _service = new TeacherClassService(_repo, _attendance, new FixedTimeProvider(new DateTimeOffset(Today.AddHours(9), TimeSpan.Zero)),
            NullLogger<TeacherClassService>.Instance);
    }

    private void AddCard(int classId, string code, int teacherId = Teacher, int majorId = 1, string majorCode = "SE",
        string subjectCode = "WEB301", string subjectName = "Lập trình Web", int students = 3, params DateTime[] sessionDates)
    {
        _repo.Classes.Add(new TeacherClassRow(classId, code, majorId, majorCode, subjectCode, subjectName,
            Today.AddDays(-30), Today.AddDays(30), 0, students, sessionDates.Select(d => (d, (int?)2)).ToList()));
        _repo.ClassTeacher[classId] = teacherId;
    }

    private void AddDetail(int teacherId = Teacher, params DateTime[] sessionDates)
    {
        _repo.Heads[ClassId] = new TeacherClassHeadRow(ClassId, "SE1801", teacherId, "WEB301", "Lập trình Web", "SE", "Kỹ thuật phần mềm",
            Today.AddDays(-14), Today.AddDays(14), 0);
        _repo.Sessions[ClassId] = sessionDates.Select((d, i) => new TeacherClassSessionDto(10 + i, i + 1, d, 2, new(9, 25), new(11, 25), "P101", 0, 0, 0)).ToList();
    }

    private static TeacherAttendanceForm Form(int sessionId, params (int Id, string? Status, string? Note)[] rows) => new()
    {
        ClassId = ClassId, SessionId = sessionId,
        Students = rows.Select(r => new TeacherAttendanceRowInput { StudentId = r.Id, Status = r.Status, Note = r.Note }).ToList()
    };

    // ---------- GetListAsync ----------

    [Fact]
    public async Task GetList_OnlyTeachersClasses_WithStatusProgressAndSchedule()
    {
        AddCard(1, "SE1801", sessionDates: [Today.AddDays(-7), Today, Today.AddDays(7), Today.AddDays(14)]);
        AddCard(2, "AI1801", teacherId: OtherTeacher);

        var list = await _service.GetListAsync(Teacher, null, null);

        var card = Assert.Single(list.Classes);
        Assert.Equal(("SE1801", 1, 1, 4, 25, "Thứ 2 · Ca 2"), (card.Code, card.Status, card.PastSessions, card.TotalSessions, card.ProgressPercent, card.Schedule));
        Assert.Equal(1, list.TotalClasses);
    }

    [Theory]
    [InlineData("  se18 ", "SE1801")]
    [InlineData("web301", "SE1801")]
    [InlineData("học máy", "AI1802")]
    public async Task GetList_SearchMatchesClassOrSubjectIgnoringCaseAndSpaces(string search, string expected)
    {
        AddCard(1, "SE1801");
        AddCard(2, "AI1802", majorId: 2, majorCode: "AI", subjectCode: "AIL303", subjectName: "Học máy cơ bản");

        var list = await _service.GetListAsync(Teacher, search, null);

        Assert.Equal(expected, Assert.Single(list.Classes).Code);
        Assert.Equal(search.Trim(), list.Search);
    }

    [Fact]
    public async Task GetList_MajorFilter_KeepsOnlyThatMajor_AndOptionsComeFromTeachersClasses()
    {
        AddCard(1, "SE1801");
        AddCard(2, "AI1802", majorId: 2, majorCode: "AI");

        var list = await _service.GetListAsync(Teacher, null, 2);

        Assert.Equal("AI1802", Assert.Single(list.Classes).Code);
        Assert.Equal(["AI", "SE"], list.Majors.Select(m => m.Label));
    }

    [Fact]
    public async Task GetList_NoClasses_ReturnsEmpty()
    {
        var list = await _service.GetListAsync(Teacher, null, 0);

        Assert.Empty(list.Classes);
        Assert.Null(list.MajorFilter);
    }

    // ---------- GetDetailAsync ----------

    [Fact]
    public async Task GetDetail_OtherTeachersClass_IsForbiddenWithoutReadingAttendance()
    {
        AddDetail(teacherId: OtherTeacher, Today);

        var outcome = await _service.GetDetailAsync(Teacher, ClassId, null);

        Assert.Equal(TeacherClassResult.Forbidden, outcome.Result);
        Assert.Null(_attendance.LastSheet);
    }

    [Fact]
    public async Task GetDetail_MissingClassOrSession_ReturnsNotFound()
    {
        Assert.Equal(TeacherClassResult.NotFound, (await _service.GetDetailAsync(Teacher, 404, null)).Result);

        AddDetail(Teacher, Today);
        Assert.Equal(TeacherClassResult.NotFound, (await _service.GetDetailAsync(Teacher, ClassId, 999)).Result);
    }

    [Fact]
    public async Task GetDetail_AttendanceRateCountsPresentAndLateOverMarked()
    {
        AddDetail(Teacher, Today.AddDays(-7), Today);
        _repo.Students[ClassId] = [new(1, "ST1", "An", "an@x", 2, 1, 1), new(2, "ST2", "Bình", "b@x", 1, 0, 3)];

        var detail = (await _service.GetDetailAsync(Teacher, ClassId, null)).Data!;

        Assert.Equal(0.5, detail.AttendanceRate); // (2+1+1+0) / 8
        Assert.Equal((1, 2), (detail.PastSessions, detail.TotalSessions));
    }

    [Fact]
    public async Task GetDetail_NoMarksYet_AttendanceRateIsNull()
    {
        AddDetail(Teacher, Today);
        _repo.Students[ClassId] = [new(1, "ST1", "An", "an@x", 0, 0, 0)];

        Assert.Null((await _service.GetDetailAsync(Teacher, ClassId, null)).Data!.AttendanceRate);
    }

    [Fact]
    public async Task GetDetail_SessionStatesAndDefaultIsToday_FocusIsToday()
    {
        AddDetail(Teacher, Today.AddDays(-7), Today, Today.AddDays(7));

        var detail = (await _service.GetDetailAsync(Teacher, ClassId, null)).Data!;

        Assert.Equal([TeacherSessionState.Past, TeacherSessionState.Today, TeacherSessionState.Upcoming], detail.Sessions.Select(s => s.State));
        Assert.Equal((11, true), (detail.Sheet!.Session.SessionId, detail.Sheet.CanEdit));
        Assert.Equal(11, detail.FocusSessionId);
        Assert.Equal((Teacher, ClassId, 11), _attendance.LastSheet);
    }

    [Fact]
    public async Task GetDetail_NoSessionToday_DefaultsToLatestPast_FocusOnNextUpcoming()
    {
        AddDetail(Teacher, Today.AddDays(-14), Today.AddDays(-7), Today.AddDays(7));

        var detail = (await _service.GetDetailAsync(Teacher, ClassId, null)).Data!;

        Assert.Equal(11, detail.Sheet!.Session.SessionId);
        Assert.Equal(12, detail.FocusSessionId);
    }

    [Fact]
    public async Task GetDetail_UpcomingSessionSelected_SheetIsReadOnly()
    {
        AddDetail(Teacher, Today.AddDays(7));

        var detail = (await _service.GetDetailAsync(Teacher, ClassId, 10)).Data!;

        Assert.False(detail.Sheet!.CanEdit);
    }

    [Fact]
    public async Task GetDetail_SheetDataConflict_ShowsPageWithMessageAndNoSheet()
    {
        AddDetail(Teacher, Today);
        _attendance.SheetFailure = AttendanceResult<AttendanceSheetDto>.Failure(AttendanceResultCode.DataConflict, new AttendanceError("Dữ liệu điểm danh hiện có không hợp lệ."));

        var outcome = await _service.GetDetailAsync(Teacher, ClassId, null);

        Assert.Equal(TeacherClassResult.Success, outcome.Result);
        Assert.Null(outcome.Data!.Sheet);
        Assert.Equal("Dữ liệu điểm danh hiện có không hợp lệ.", outcome.Message);
    }

    // ---------- SaveAttendanceAsync ----------

    [Fact]
    public async Task Save_TodaySession_SendsExactStatusesAndNotesToNgocServiceAndReturnsRefreshedPage()
    {
        AddDetail(Teacher, Today);

        var outcome = await _service.SaveAttendanceAsync(Teacher, Form(10, (1, "P", null), (2, "L", " Kẹt xe ")));

        Assert.Equal(TeacherClassResult.Success, outcome.Result);
        Assert.Equal("Đã lưu điểm danh 2 sinh viên.", outcome.Message);
        Assert.Equal((ClassId, 10), (_attendance.LastSave!.ClassRoomId, _attendance.LastSave.ClassSessionId));
        Assert.Equal([new(1, "P", null), new(2, "L", " Kẹt xe ")], _attendance.LastSave.Students!);
        Assert.Equal(10, outcome.Data!.Sheet!.Session.SessionId);
    }

    [Fact]
    public async Task Save_UpcomingSession_IsLockedWithoutCallingNgocService()
    {
        AddDetail(Teacher, Today.AddDays(1));

        var outcome = await _service.SaveAttendanceAsync(Teacher, Form(10, (1, "P", null)));

        Assert.Equal(TeacherClassResult.SessionLocked, outcome.Result);
        Assert.Equal(0, _attendance.SaveCalls);
    }

    [Fact]
    public async Task Save_OtherTeacherOrUnknownSession_IsRejectedWithoutSaving()
    {
        AddDetail(OtherTeacher, Today);
        Assert.Equal(TeacherClassResult.Forbidden, (await _service.SaveAttendanceAsync(Teacher, Form(10, (1, "P", null)))).Result);

        AddDetail(Teacher, Today);
        Assert.Equal(TeacherClassResult.NotFound, (await _service.SaveAttendanceAsync(Teacher, Form(999, (1, "P", null)))).Result);
        Assert.Equal(0, _attendance.SaveCalls);
    }

    [Fact]
    public async Task Save_NgocServiceRejects_PassesItsMessageThrough()
    {
        AddDetail(Teacher, Today);
        _attendance.SaveFailure = AttendanceResult<int>.Failure(AttendanceResultCode.RosterChanged,
            new AttendanceError("Danh sách sinh viên đã thay đổi hoặc có người không đủ điều kiện. Hãy tải lại phiếu điểm danh."));

        var outcome = await _service.SaveAttendanceAsync(Teacher, Form(10, (1, "P", null)));

        Assert.Equal(TeacherClassResult.AttendanceFailed, outcome.Result);
        Assert.StartsWith("Danh sách sinh viên đã thay đổi", outcome.Message);
        Assert.Null(outcome.Data);
    }
}
