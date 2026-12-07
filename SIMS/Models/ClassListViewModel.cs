namespace SIMS.Models;

/// <summary>Trang Quản lý lớp học (Admin): dòng sau lọc, bộ lọc đang chọn, lựa chọn cho các select, số đếm chip, tổng số lớp.</summary>
public sealed record ClassListViewModel(
    IReadOnlyList<ClassListItemDto> Rows,
    string? Search,
    int? MajorFilter,
    int? SubjectFilter,
    string? SemesterFilter,
    ClassQuickFilter QuickFilter,
    IReadOnlyDictionary<ClassQuickFilter, int> Counts,
    IReadOnlyList<SubjectOptionDto> Majors,
    IReadOnlyList<SubjectOptionDto> Subjects,
    IReadOnlyList<string> Semesters,
    int Total);
