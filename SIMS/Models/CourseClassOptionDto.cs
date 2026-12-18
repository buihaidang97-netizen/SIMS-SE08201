namespace SIMS.Models;

// [DTO LỚP CHO DROPDOWN] Dùng khi giao bài và đăng học liệu; Label hiển thị "Mã lớp — Tên môn".
/// <summary>Lớp để chọn khi giao bài / đăng học liệu (kèm môn để hiển thị và lưu SubjectId của học liệu).</summary>
public sealed record CourseClassOptionDto(int ClassId, string ClassCode, int SubjectId, string SubjectCode, string SubjectName)
{
    public string Label => $"{ClassCode} — {SubjectName}";
}
