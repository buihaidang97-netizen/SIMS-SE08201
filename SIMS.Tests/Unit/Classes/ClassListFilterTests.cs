using Microsoft.Extensions.Logging.Abstractions;
using SIMS.Models;
using SIMS.Services;

namespace SIMS.Tests.Unit.Classes;

/// <summary>ClassService.GetListAsync – tìm kiếm, lọc ngành / môn / học kỳ, bộ lọc nhanh trang Quản lý lớp học (Admin).</summary>
public sealed class ClassListFilterTests
{
    private static readonly DateTime Today = new(2026, 12, 7);
    private readonly FakeClassRepository _repo = new();
    private readonly ClassService _service;

    public ClassListFilterTests()
    {
        var start = Today.AddDays(-10);
        _repo.ListResult =
        [
            // Đang học (theo ngày, dù trạng thái lưu = 0), đầy lớp.
            Row(1, "SE1801", "Nguyễn Giảng Viên", students: 30, capacity: 30, start, Today.AddDays(30), stored: 0, majorId: 1, "CNTT", 10, "WEB301", "Lập trình Web", "2026.1"),
            // Chưa mở, chưa có GV.
            Row(2, "SE1802", null, students: 5, capacity: 30, Today.AddDays(3), Today.AddDays(60), stored: 1, majorId: 1, "CNTT", 11, "DB202", "Cơ sở dữ liệu", "2026.2"),
            // Đã đóng.
            Row(3, "BA1801", "Trần Thầy", students: 20, capacity: 25, Today.AddDays(-90), Today.AddDays(-1), stored: 1, majorId: 2, "QTKD", 12, "MKT201", "Marketing", "2026.1"),
            // Thiếu ngày → giữ trạng thái lưu (đang học), chưa có GV.
            Row(4, "SE1803", null, students: 0, capacity: 40, null, null, stored: 1, majorId: 1, "CNTT", 10, "WEB301", "Lập trình Web", null)
        ];
        _service = new ClassService(_repo, new FakeAnnouncementService(), new FixedTimeProvider(new DateTimeOffset(Today.AddHours(9), TimeSpan.Zero)),
            NullLogger<ClassService>.Instance);
    }

    private static ClassListItemDto Row(int id, string code, string? teacher, int students, int capacity, DateTime? start, DateTime? end, int stored,
        int majorId, string majorName, int subjectId, string subjectCode, string subjectName, string? semester) =>
        new(id, code, null, majorName, subjectCode, subjectName, teacher, students, capacity, semester, stored, 0, 0, start, end, majorId, subjectId);

    private static string[] Codes(ClassListViewModel page) => page.Rows.Select(c => c.Code).ToArray();

    [Fact]
    public async Task NoFilter_ReturnsAll_CountsUseComputedStatus_AndBuildsOptions()
    {
        var page = await _service.GetListAsync(null);

        Assert.Equal(4, page.Rows.Count);
        Assert.Equal((4, 2, 1, 1, 1, 2), (page.Counts[ClassQuickFilter.All], page.Counts[ClassQuickFilter.Ongoing], page.Counts[ClassQuickFilter.NotStarted],
            page.Counts[ClassQuickFilter.Closed], page.Counts[ClassQuickFilter.Full], page.Counts[ClassQuickFilter.NoTeacher]));
        Assert.Equal(["CNTT", "QTKD"], page.Majors.Select(m => m.Label));
        Assert.Equal(["DB202 — Cơ sở dữ liệu", "MKT201 — Marketing", "WEB301 — Lập trình Web"], page.Subjects.Select(s => s.Label));
        Assert.Equal(["2026.2", "2026.1"], page.Semesters);
    }

    [Theory]
    [InlineData(" se180 ", new[] { "SE1801", "SE1802", "SE1803" })]  // mã lớp
    [InlineData("marketing", new[] { "BA1801" })]                     // tên môn
    [InlineData("DB202", new[] { "SE1802" })]                         // mã môn
    [InlineData("giảng viên", new[] { "SE1801" })]                    // giảng viên
    public async Task Search_MatchesCodeSubjectTeacher(string search, string[] expected)
    {
        Assert.Equal(expected, Codes(await _service.GetListAsync(search)));
    }

    [Fact]
    public async Task MajorSubjectSemester_FilterTogether()
    {
        Assert.Equal(["SE1801", "SE1803"], Codes(await _service.GetListAsync(null, major: 1, subject: 10)));
        Assert.Equal(["SE1801"], Codes(await _service.GetListAsync(null, major: 1, subject: 10, semester: " 2026.1 ")));
    }

    [Theory]
    [InlineData(ClassQuickFilter.Ongoing, new[] { "SE1801", "SE1803" })]
    [InlineData(ClassQuickFilter.NotStarted, new[] { "SE1802" })]
    [InlineData(ClassQuickFilter.Closed, new[] { "BA1801" })]
    [InlineData(ClassQuickFilter.Full, new[] { "SE1801" })]
    [InlineData(ClassQuickFilter.NoTeacher, new[] { "SE1802", "SE1803" })]
    public async Task QuickFilter_FiltersRows(ClassQuickFilter filter, string[] expected)
    {
        Assert.Equal(expected, Codes(await _service.GetListAsync(null, filter: filter)));
    }

    [Fact]
    public async Task Counts_AreComputedAfterSearchAndSelects()
    {
        var page = await _service.GetListAsync("SE", major: 1, filter: ClassQuickFilter.Closed);

        Assert.Empty(page.Rows);
        Assert.Equal((3, 2, 1, 0, 2), (page.Counts[ClassQuickFilter.All], page.Counts[ClassQuickFilter.Ongoing], page.Counts[ClassQuickFilter.NotStarted],
            page.Counts[ClassQuickFilter.Closed], page.Counts[ClassQuickFilter.NoTeacher]));
        Assert.Equal(4, page.Total);
    }

    [Fact]
    public async Task UnknownSelectValuesAndFilter_AreIgnored()
    {
        var page = await _service.GetListAsync(null, major: 99, subject: 99, semester: "1999.9", filter: (ClassQuickFilter)77);

        Assert.Equal(4, page.Rows.Count);
        Assert.Equal(((int?)null, (int?)null, (string?)null, ClassQuickFilter.All), (page.MajorFilter, page.SubjectFilter, page.SemesterFilter, page.QuickFilter));
    }
}
