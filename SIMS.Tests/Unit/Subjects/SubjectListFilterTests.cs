using SIMS.Models;
using SIMS.Services;
using SIMS.Tests.Unit.Classes;

namespace SIMS.Tests.Unit.Subjects;

/// <summary>SubjectService.GetListAsync – tìm kiếm, lọc ngành / tín chỉ, bộ lọc nhanh trang Quản lý môn học.</summary>
public sealed class SubjectListFilterTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 8, 9, 0, 0, TimeSpan.FromHours(7));
    private readonly FakeSubjectRepository _repo = new();
    private readonly SubjectService _service;

    public SubjectListFilterTests()
    {
        _repo.MajorOptionsResult = [new(1, "IT — CNTT"), new(2, "BA — QTKD")];
        _repo.ListResult =
        [
            new SubjectListItemDto(10, "WEB301", "Lập trình Web", "ASP.NET Core MVC", 3, "CNTT", "PRG101", MajorId: 1, ClassCount: 2),
            new SubjectListItemDto(11, "PRG101", "Lập trình cơ bản", null, 4, "CNTT", null, MajorId: 1, ClassCount: 1),
            new SubjectListItemDto(12, "MKT201", "Marketing căn bản", "Nghiên cứu thị trường", 3, "QTKD", null, MajorId: 2, ClassCount: 0),
            new SubjectListItemDto(13, "DB202", "Cơ sở dữ liệu", null, 2, "CNTT", "PRG101", MajorId: 1, ClassCount: 0)
        ];
        // Hôm nay (giờ máy) = 08/12/2026. WEB301: 1 lớp đang học + 1 lớp đã đóng; PRG101: 1 lớp đã đóng.
        _repo.ClassSpans =
        [
            Span(10, "2026-11-01", "2026-12-31"),
            Span(10, "2026-01-05", "2026-04-30"),
            Span(11, "2026-01-05", "2026-04-30")
        ];
        _service = new SubjectService(_repo, new FixedTimeProvider(Now));
    }

    private static SubjectClassSpan Span(int subjectId, string start, string end, int status = ClassStatusRules.NotStarted) =>
        new(subjectId, DateTime.Parse(start), DateTime.Parse(end), status);

    private static string[] Codes(SubjectListViewModel page) => page.Rows.Select(s => s.Code).ToArray();

    [Fact]
    public async Task NoFilter_ReturnsAllByCode_CountsOptions()
    {
        var page = await _service.GetListAsync(null);

        Assert.Equal(["DB202", "MKT201", "PRG101", "WEB301"], Codes(page));
        Assert.Equal((4, 2, 2, 1), (page.Counts[SubjectQuickFilter.All], page.Counts[SubjectQuickFilter.HasPrerequisite],
            page.Counts[SubjectQuickFilter.NoClasses], page.Counts[SubjectQuickFilter.Teaching]));
        Assert.Equal([2, 3, 4], page.CreditOptions);
        Assert.Equal(2, page.Majors.Count);
    }

    [Theory]
    [InlineData(" web301 ", new[] { "WEB301" })]
    [InlineData("lập trình", new[] { "PRG101", "WEB301" })]
    [InlineData("THỊ TRƯỜNG", new[] { "MKT201" })]
    public async Task Search_MatchesCodeNameDescription(string search, string[] expected)
    {
        Assert.Equal(expected, Codes(await _service.GetListAsync(search)));
    }

    [Fact]
    public async Task MajorAndCredits_FilterTogether()
    {
        var page = await _service.GetListAsync(null, major: 1, credits: 3);

        Assert.Equal(["WEB301"], Codes(page));
        Assert.Equal((1, 3), (page.MajorFilter, page.CreditsFilter));
    }

    [Theory]
    [InlineData(SubjectQuickFilter.HasPrerequisite, new[] { "DB202", "WEB301" })]
    [InlineData(SubjectQuickFilter.NoClasses, new[] { "DB202", "MKT201" })]
    [InlineData(SubjectQuickFilter.Teaching, new[] { "WEB301" })]
    public async Task QuickFilter_FiltersRows(SubjectQuickFilter filter, string[] expected)
    {
        Assert.Equal(expected, Codes(await _service.GetListAsync(null, filter: filter)));
    }

    [Fact]
    public async Task Counts_AreComputedAfterSearchAndSelects()
    {
        var page = await _service.GetListAsync("lập trình", major: 1, filter: SubjectQuickFilter.NoClasses);

        Assert.Empty(page.Rows);
        Assert.Equal((2, 1, 0, 1), (page.Counts[SubjectQuickFilter.All], page.Counts[SubjectQuickFilter.HasPrerequisite],
            page.Counts[SubjectQuickFilter.NoClasses], page.Counts[SubjectQuickFilter.Teaching]));
        Assert.Equal(4, page.Total);
    }

    [Fact]
    public async Task UnknownMajorCreditsFilter_AreIgnored()
    {
        var page = await _service.GetListAsync("  ", major: 99, credits: 7, filter: (SubjectQuickFilter)42);

        Assert.Equal(4, page.Rows.Count);
        Assert.Equal(((int?)null, (int?)null, SubjectQuickFilter.All, (string?)null), (page.MajorFilter, page.CreditsFilter, page.QuickFilter, page.Search));
    }

    // ---- Số lớp đang học do service tính từ ngày + trạng thái đã lưu ----

    [Theory]
    [InlineData("2026-12-08", "2026-12-20", 1)] // bắt đầu hôm nay
    [InlineData("2026-11-01", "2026-12-08", 1)] // kết thúc hôm nay
    [InlineData("2026-11-01", "2026-12-07", 0)] // vừa hết hôm qua
    [InlineData("2026-12-09", "2026-12-20", 0)] // bắt đầu ngày mai
    public async Task ActiveClassCount_UsesDatesAroundToday(string start, string end, int expectedActive)
    {
        _repo.ClassSpans = [Span(12, start, end)];

        var row = (await _service.GetListAsync(null)).Rows.Single(r => r.SubjectId == 12);

        Assert.Equal(expectedActive, row.ActiveClassCount);
    }

    [Theory]
    [InlineData(ClassStatusRules.Ongoing, 1)]
    [InlineData(ClassStatusRules.NotStarted, 0)]
    [InlineData(ClassStatusRules.Closed, 0)]
    public async Task ActiveClassCount_ClassWithoutDates_UsesStoredStatus(int storedStatus, int expectedActive)
    {
        _repo.ClassSpans = [new SubjectClassSpan(12, null, null, storedStatus)];

        var row = (await _service.GetListAsync(null)).Rows.Single(r => r.SubjectId == 12);

        Assert.Equal(expectedActive, row.ActiveClassCount);
    }

    [Fact]
    public async Task ActiveClassCount_SubjectWithoutClasses_IsZero_AndCountsEachSubjectSeparately()
    {
        _repo.ClassSpans = [Span(10, "2026-12-01", "2026-12-30"), Span(10, "2026-12-05", "2026-12-30"), Span(11, "2026-12-01", "2026-12-30")];

        var rows = (await _service.GetListAsync(null)).Rows.ToDictionary(r => r.SubjectId, r => r.ActiveClassCount);

        Assert.Equal((2, 1, 0, 0), (rows[10], rows[11], rows[12], rows[13]));
    }
}
