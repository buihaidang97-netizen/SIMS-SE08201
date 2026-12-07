namespace SIMS.Models;

/// <summary>Trang Quản lý chuyên ngành: các dòng sau lọc, bộ lọc đang chọn, số đếm từng chip (theo từ khóa) và tổng số ngành.</summary>
public sealed record MajorListViewModel(
    IReadOnlyList<MajorListItemDto> Rows,
    string? Search,
    MajorSort Sort,
    MajorQuickFilter QuickFilter,
    IReadOnlyDictionary<MajorQuickFilter, int> Counts,
    int Total);
