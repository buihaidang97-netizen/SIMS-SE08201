namespace SIMS.Models;

/// <summary>Học liệu của một môn, kèm các mã lớp sinh viên đang học môn đó.</summary>
public sealed record MaterialGroup(int SubjectId, string SubjectCode, string SubjectName, string ClassCodes, IReadOnlyList<MaterialItemDto> Items);
