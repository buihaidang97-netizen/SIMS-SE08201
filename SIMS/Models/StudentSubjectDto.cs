namespace SIMS.Models;

/// <summary>Môn của một lớp sinh viên đang học (ghi danh Active).</summary>
public sealed record StudentSubjectDto(int SubjectId, string SubjectCode, string SubjectName, string ClassCode);
