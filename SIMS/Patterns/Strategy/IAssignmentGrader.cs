namespace SIMS.Patterns.Strategy;

/// <summary>
/// Strategy chấm bài: mỗi loại bài (Assignment.Type) có một cách chấm riêng.
/// Thêm loại bài mới = thêm class cài interface này và đăng ký DI, không sửa GradingService (OCP).
/// </summary>
public interface IAssignmentGrader
{
    /// <summary>Loại bài mà grader này phụ trách, so khớp không phân biệt hoa thường với Assignment.Type.</summary>
    string AssignmentType { get; }

    GradeOutcome Grade(GradingInput input);
}
