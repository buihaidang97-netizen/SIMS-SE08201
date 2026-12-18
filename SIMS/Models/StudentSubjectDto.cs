namespace SIMS.Models;

// [DTO MÔN SV ĐANG HỌC] Dùng để lọc học liệu SV được xem/tải.
/// <summary>Môn của một lớp sinh viên đang học (ghi danh Active).</summary>
public sealed record StudentSubjectDto(int SubjectId, string SubjectCode, string SubjectName, string ClassCode);
