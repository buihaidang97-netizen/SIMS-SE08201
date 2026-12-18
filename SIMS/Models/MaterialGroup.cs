namespace SIMS.Models;

// [NHÓM HỌC LIỆU THEO MÔN] Trang học liệu của SV: mỗi môn 1 khối, kèm các lớp SV học môn đó.
/// <summary>Học liệu của một môn, kèm các mã lớp sinh viên đang học môn đó.</summary>
public sealed record MaterialGroup(int SubjectId, string SubjectCode, string SubjectName, string ClassCodes, IReadOnlyList<MaterialItemDto> Items);
