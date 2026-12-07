namespace SIMS.Models;

/// <summary>
/// Dữ liệu khối "Xếp sinh viên vào lớp". <see cref="MajorFilter"/> = 0 là tất cả ngành;
/// <see cref="Total"/> là số SV khả dụng theo bộ lọc, <see cref="Students"/> chỉ gồm tối đa N dòng đầu.
/// </summary>
public sealed record EnrollPanelDto(
    bool CanEnroll,
    string? Search,
    int MajorFilter,
    IReadOnlyList<ClassOptionDto> Majors,
    int Total,
    IReadOnlyList<AvailableStudentDto> Students);
