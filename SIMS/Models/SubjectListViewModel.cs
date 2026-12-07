namespace SIMS.Models;

/// <summary>Trang Quản lý môn học: dòng sau lọc, bộ lọc đang chọn, lựa chọn cho các select, số đếm chip và tổng số môn.</summary>
public sealed record SubjectListViewModel(
    IReadOnlyList<SubjectListItemDto> Rows,
    string? Search,
    int? MajorFilter,
    int? CreditsFilter,
    SubjectQuickFilter QuickFilter,
    IReadOnlyDictionary<SubjectQuickFilter, int> Counts,
    IReadOnlyList<SubjectOptionDto> Majors,
    IReadOnlyList<int> CreditOptions,
    int Total);
