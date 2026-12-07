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
    private readonly TeacherClassService _service;

    public TeacherClassServiceTests()
    {
        _service = new TeacherClassService(_repo, new FixedTimeProvider(new DateTimeOffset(Today.AddHours(9), TimeSpan.Zero)));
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

    [Theory]
    [InlineData(TeacherClassQuickFilter.All, new[] { "AI1803", "SE1801", "SE1802" })]
    [InlineData(TeacherClassQuickFilter.Teaching, new[] { "SE1801", "SE1802" })]
    [InlineData(TeacherClassQuickFilter.NotStarted, new[] { "AI1803" })]
    [InlineData(TeacherClassQuickFilter.Today, new[] { "SE1801" })]
    public async Task GetList_QuickFilter_KeepsMatchingClasses(TeacherClassQuickFilter filter, string[] expected)
    {
        AddQuickFilterClasses();

        var list = await _service.GetListAsync(Teacher, null, null, filter);

        Assert.Equal(expected, list.Classes.Select(c => c.Code).Order());
        Assert.Equal(filter, list.QuickFilter);
    }

    [Fact]
    public async Task GetList_QuickFilterCounts_FollowSearchAndMajor_NotTheActiveQuickFilter()
    {
        AddQuickFilterClasses();

        var all = await _service.GetListAsync(Teacher, null, null, TeacherClassQuickFilter.Today);
        var searched = await _service.GetListAsync(Teacher, "SE18", null, TeacherClassQuickFilter.NotStarted);

        Assert.Equal(new TeacherClassFilterCounts(3, 2, 1, 1), all.Counts);
        Assert.Equal(new TeacherClassFilterCounts(2, 2, 0, 1), searched.Counts);
        Assert.Empty(searched.Classes);
        Assert.True(all.Classes.Single().HasSessionToday);
    }

    [Fact]
    public async Task GetList_UnknownQuickFilterValue_FallsBackToAll()
    {
        AddQuickFilterClasses();

        var list = await _service.GetListAsync(Teacher, null, null, (TeacherClassQuickFilter)99);

        Assert.Equal((TeacherClassQuickFilter.All, 3), (list.QuickFilter, list.Classes.Count));
    }

    // Đang dạy có buổi hôm nay (SE1801), đang dạy không có buổi hôm nay (SE1802), chưa mở (AI1803).
    private void AddQuickFilterClasses()
    {
        AddCard(1, "SE1801", sessionDates: [Today.AddDays(-7), Today]);
        AddCard(2, "SE1802", sessionDates: [Today.AddDays(-2), Today.AddDays(5)]);
        _repo.Classes.Add(new TeacherClassRow(3, "AI1803", 2, "AI", "AIL303", "Học máy", Today.AddDays(10), Today.AddDays(60), 0, 0,
            [(Today.AddDays(10), (int?)1)]));
        _repo.ClassTeacher[3] = Teacher;
    }

    // ---------- GetDetailAsync ----------

    [Fact]
    public async Task GetDetail_OtherTeachersClass_IsForbiddenWithoutData()
    {
        AddDetail(teacherId: OtherTeacher, Today);

        var outcome = await _service.GetDetailAsync(Teacher, ClassId);

        Assert.Equal(TeacherClassResult.Forbidden, outcome.Result);
        Assert.Null(outcome.Data);
    }

    [Fact]
    public async Task GetDetail_MissingClass_ReturnsNotFound()
    {
        Assert.Equal(TeacherClassResult.NotFound, (await _service.GetDetailAsync(Teacher, 404)).Result);
    }

    [Fact]
    public async Task GetDetail_AttendanceRateCountsPresentAndLateOverMarked()
    {
        AddDetail(Teacher, Today.AddDays(-7), Today);
        _repo.Students[ClassId] = [new(1, "ST1", "An", "an@x", 2, 1, 1), new(2, "ST2", "Bình", "b@x", 1, 0, 3)];

        var detail = (await _service.GetDetailAsync(Teacher, ClassId)).Data!;

        Assert.Equal(0.5, detail.AttendanceRate); // (2+1+1+0) / 8
        Assert.Equal((1, 2), (detail.PastSessions, detail.TotalSessions));
    }

    [Fact]
    public async Task GetDetail_NoMarksYet_AttendanceRateIsNull()
    {
        AddDetail(Teacher, Today);
        _repo.Students[ClassId] = [new(1, "ST1", "An", "an@x", 0, 0, 0)];

        Assert.Null((await _service.GetDetailAsync(Teacher, ClassId)).Data!.AttendanceRate);
    }

    [Fact]
    public async Task GetDetail_SessionStates_FocusIsToday()
    {
        AddDetail(Teacher, Today.AddDays(-7), Today, Today.AddDays(7));

        var detail = (await _service.GetDetailAsync(Teacher, ClassId)).Data!;

        Assert.Equal([TeacherSessionState.Past, TeacherSessionState.Today, TeacherSessionState.Upcoming], detail.Sessions.Select(s => s.State));
        Assert.Equal(11, detail.FocusSessionId);
    }

    [Fact]
    public async Task GetDetail_NoSessionToday_FocusOnNextUpcoming_AndScheduleSummarised()
    {
        AddDetail(Teacher, Today.AddDays(-14), Today.AddDays(-7), Today.AddDays(7));

        var detail = (await _service.GetDetailAsync(Teacher, ClassId)).Data!;

        Assert.Equal(12, detail.FocusSessionId);
        Assert.Equal((2, "Thứ 2 · Ca 2"), (detail.PastSessions, detail.Schedule));
    }

}
