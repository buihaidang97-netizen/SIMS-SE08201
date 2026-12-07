namespace SIMS.Models;

public sealed class TeacherMaterialsViewModel
{
    public IReadOnlyList<MaterialItemDto> Items { get; init; } = [];
    public IReadOnlyList<CourseClassOptionDto> Classes { get; init; } = [];
    public string? Search { get; init; }
    public int? SubjectId { get; init; }
    public MaterialUploadViewModel Upload { get; init; } = new();
}
