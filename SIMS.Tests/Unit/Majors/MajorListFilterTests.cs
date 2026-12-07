using SIMS.Models;
using SIMS.Services;

namespace SIMS.Tests.Unit.Majors;

/// <summary>MajorService.GetListAsync – tìm kiếm, sắp xếp, bộ lọc nhanh trang Quản lý chuyên ngành.</summary>
public sealed class MajorListFilterTests
{
    private readonly FakeMajorRepository _repo = new();
    private readonly MajorService _service;

    public MajorListFilterTests()
    {
        _repo.ListResult =
        [
            new MajorListItemDto(1, "IT", "Công nghệ thông tin", "Lập trình phần mềm", SubjectCount: 5, StudentCount: 30),
            new MajorListItemDto(2, "BA", "Quản trị kinh doanh", null, SubjectCount: 2, StudentCount: 0),
            new MajorListItemDto(3, "GD", "Thiết kế đồ họa", "Mỹ thuật số", SubjectCount: 0, StudentCount: 4),
            new MajorListItemDto(4, "AI", "Trí tuệ nhân tạo", null, SubjectCount: 0, StudentCount: 0)
        ];
        _service = new MajorService(_repo);
    }

    private static string[] Codes(MajorListViewModel page) => page.Rows.Select(m => m.Code).ToArray();

    [Fact]
    public async Task NoFilter_ReturnsAllByCode_WithTotalAndCounts()
    {
        var page = await _service.GetListAsync(null);

        Assert.Equal(["AI", "BA", "GD", "IT"], Codes(page));
        Assert.Equal(4, page.Total);
        Assert.Equal((4, 2, 2, 1), (page.Counts[MajorQuickFilter.All], page.Counts[MajorQuickFilter.HasStudents],
            page.Counts[MajorQuickFilter.NoSubjects], page.Counts[MajorQuickFilter.Empty]));
    }

    [Theory]
    [InlineData("  it ", new[] { "IT" })]            // mã, trim, không phân biệt hoa thường
    [InlineData("quản trị", new[] { "BA" })]         // tên
    [InlineData("MỸ THUẬT", new[] { "GD" })]          // mô tả
    [InlineData("không có", new string[0])]
    public async Task Search_MatchesCodeNameDescription(string search, string[] expected)
    {
        Assert.Equal(expected, Codes(await _service.GetListAsync(search)));
    }

    [Theory]
    [InlineData(MajorQuickFilter.HasStudents, new[] { "GD", "IT" })]
    [InlineData(MajorQuickFilter.NoSubjects, new[] { "AI", "GD" })]
    [InlineData(MajorQuickFilter.Empty, new[] { "AI" })]
    public async Task QuickFilter_FiltersRows(MajorQuickFilter filter, string[] expected)
    {
        var page = await _service.GetListAsync(null, filter: filter);

        Assert.Equal(expected, Codes(page));
        Assert.Equal(filter, page.QuickFilter);
    }

    [Fact]
    public async Task Counts_AreComputedAfterSearch_NotAfterChip()
    {
        var page = await _service.GetListAsync("thông tin", filter: MajorQuickFilter.Empty);

        Assert.Empty(page.Rows);
        Assert.Equal(1, page.Counts[MajorQuickFilter.All]);
        Assert.Equal(1, page.Counts[MajorQuickFilter.HasStudents]);
        Assert.Equal(0, page.Counts[MajorQuickFilter.Empty]);
        Assert.Equal(4, page.Total);
    }

    [Theory]
    [InlineData(MajorSort.MostStudents, new[] { "IT", "GD", "AI", "BA" })]
    [InlineData(MajorSort.MostSubjects, new[] { "IT", "BA", "AI", "GD" })]
    public async Task Sort_OrdersDescending_ThenByCode(MajorSort sort, string[] expected)
    {
        Assert.Equal(expected, Codes(await _service.GetListAsync(null, sort)));
    }

    [Fact]
    public async Task UnknownValuesAndLongSearch_FallBackToDefaults()
    {
        var page = await _service.GetListAsync(new string('x', 150), (MajorSort)99, (MajorQuickFilter)99);

        Assert.Equal((MajorSort.Code, MajorQuickFilter.All, 100), (page.Sort, page.QuickFilter, page.Search!.Length));
        Assert.Null((await _service.GetListAsync("   ")).Search);
    }
}
