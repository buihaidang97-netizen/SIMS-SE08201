namespace SIMS.Models;

// Một dòng trong bảng danh sách môn học, kèm tên ngành và mã môn tiên quyết (chỉ để tham khảo).
public record SubjectListItemDto(
    int SubjectId,
    string Code,
    string Name,
    string? Description,
    int Credits,
    string MajorName,
    string? PrerequisiteCode,
    int MajorId = 0,
    int ClassCount = 0,
    int ActiveClassCount = 0);
