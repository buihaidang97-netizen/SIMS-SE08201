namespace SIMS.Models;

/// <summary>Giá trị lưu ở Assignment.Type; Strategy chọn cách chấm theo đúng chuỗi này.</summary>
public static class AssignmentTypes
{
    public const string Essay = "Essay";
    public const string Quiz = "Quiz";

    public static readonly string[] All = { Essay, Quiz };

    public static string Label(string? type) => string.Equals(type, Quiz, StringComparison.OrdinalIgnoreCase) ? "Trắc nghiệm" : "Tự luận";

    public static bool IsQuiz(string? type) => string.Equals(type, Quiz, StringComparison.OrdinalIgnoreCase);
}
