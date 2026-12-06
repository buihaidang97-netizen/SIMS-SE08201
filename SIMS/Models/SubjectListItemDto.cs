namespace SIMS.Models;

// Một dòng trong bảng danh sách môn học, kèm tên ngành.
public record SubjectListItemDto(
    int SubjectId,
    string Code,
    string Name,
    string? Description,
    int Credits,
    string MajorName);
