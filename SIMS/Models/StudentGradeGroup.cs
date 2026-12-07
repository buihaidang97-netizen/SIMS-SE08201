namespace SIMS.Models;

/// <summary>Bảng điểm một lớp; Average10 là trung bình các bài đã có điểm, quy về thang 10.</summary>
public sealed record StudentGradeGroup(int ClassId, string ClassCode, string SubjectName, double? Average10, IReadOnlyList<StudentAssignmentItem> Items);
