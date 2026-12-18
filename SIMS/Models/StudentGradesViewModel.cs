namespace SIMS.Models;

// [VIEWMODEL BẢNG ĐIỂM SV] -> Views/Submission/Grades.cshtml.
// Rank: XẾP LOẠI theo điểm TB thang 10: >= 9 Xuất sắc, >= 8 Giỏi, >= 6.5 Khá, >= 5 Trung bình, còn lại Yếu.
public sealed class StudentGradesViewModel
{
    public IReadOnlyList<StudentGradeGroup> Groups { get; init; } = [];
    public IReadOnlyList<(int ClassId, string Label)> Classes { get; init; } = [];
    public int? ClassId { get; init; }
    public string? Search { get; init; }

    public double? OverallAverage10 { get; init; }
    public int ScoredCount { get; init; }
    public int TotalCount { get; init; }
    public int Credits { get; init; }

    public string Rank => OverallAverage10 switch
    {
        null => "Chưa có điểm",
        >= 9 => "Xuất sắc",
        >= 8 => "Giỏi",
        >= 6.5 => "Khá",
        >= 5 => "Trung bình",
        _ => "Yếu"
    };
}
