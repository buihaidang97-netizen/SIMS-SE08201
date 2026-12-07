namespace SIMS.Models;

public sealed record GradeReportRow(string StudentName, string? StudentCode, string AssignmentTitle, string SubjectName,
    string ClassCode, double Score, double MaxScore, DateTime? GradedAt)
{
    /// <summary>Điểm quy về thang 10 để so sánh các bài khác thang.</summary>
    public double Score10 => MaxScore <= 0 ? 0 : Score * 10 / MaxScore;
}
