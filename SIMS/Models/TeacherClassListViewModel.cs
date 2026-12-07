namespace SIMS.Models;

/// <summary>Trang Lớp phụ trách: thẻ lớp sau lọc, bộ lọc hiện tại, số lớp từng bộ lọc nhanh và các ngành có lớp của giảng viên.</summary>
public sealed record TeacherClassListViewModel(
    IReadOnlyList<TeacherClassCardDto> Classes,
    string? Search,
    int? MajorFilter,
    IReadOnlyList<ClassOptionDto> Majors,
    int TotalClasses,
    TeacherClassQuickFilter QuickFilter = TeacherClassQuickFilter.All,
    TeacherClassFilterCounts? Counts = null);
