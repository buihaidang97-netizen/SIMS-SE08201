namespace SIMS.Models;

// [BẢNG ĐIỂM 1 LỚP] Trang /Submission/Grades: mỗi lớp 1 khối, Average10 = điểm TB thang 10 của lớp đó.
/// <summary>Bảng điểm một lớp; Average10 là trung bình các bài đã có điểm, quy về thang 10.</summary>
public sealed record StudentGradeGroup(int ClassId, string ClassCode, string SubjectName, double? Average10, IReadOnlyList<StudentAssignmentItem> Items);
