namespace SIMS.Models;

/// <summary>Lớp để chọn khi giao bài / đăng học liệu (kèm môn để hiển thị và lưu SubjectId của học liệu).</summary>
public sealed record CourseClassOptionDto(int ClassId, string ClassCode, int SubjectId, string SubjectCode, string SubjectName)
{
    public string Label => $"{ClassCode} — {SubjectName}";
}
