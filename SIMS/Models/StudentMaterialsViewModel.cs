namespace SIMS.Models;

// [VIEWMODEL TRANG HỌC LIỆU CỦA SV] -> Views/Material/Student.cshtml.
public sealed class StudentMaterialsViewModel
{
    public IReadOnlyList<MaterialGroup> Groups { get; init; } = [];
    public IReadOnlyList<(int SubjectId, string Label)> Subjects { get; init; } = [];
    public string? Search { get; init; }
    public int? SubjectId { get; init; }
}
