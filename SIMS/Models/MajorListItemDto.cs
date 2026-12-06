namespace SIMS.Models;

// Một dòng trong bảng danh sách chuyên ngành, kèm số môn và số sinh viên thuộc ngành.
public record MajorListItemDto(
    int MajorId,
    string Code,
    string Name,
    string? Description,
    int SubjectCount,
    int StudentCount);
