using System.Globalization;
using System.Text.RegularExpressions;
using SIMS.Models;

namespace SIMS.Patterns.Strategy;

/// <summary>
/// Chấm trắc nghiệm tự động: điểm = số câu đúng / tổng số câu × MaxScore (làm tròn 2 chữ số).
/// Câu A–D so khớp chữ cái; câu điền khuyết bỏ khoảng trắng thừa, không phân biệt hoa thường,
/// chấp nhận bất kỳ đáp án nào trong CorrectText (cách nhau bởi |).
/// </summary>
public sealed partial class QuizGrader : IAssignmentGrader
{
    public string AssignmentType => AssignmentTypes.Quiz;

    public GradeOutcome Grade(GradingInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        var questions = input.Questions ?? [];
        if (questions.Count == 0)
            throw new InvalidOperationException("Bài trắc nghiệm chưa có câu hỏi nên không thể chấm.");

        var answers = input.Answers ?? new Dictionary<int, string?>();
        var correctness = new Dictionary<int, bool>(questions.Count);
        foreach (var question in questions)
        {
            answers.TryGetValue(question.QuestionId, out var answer);
            correctness[question.QuestionId] = IsCorrect(question, answer);
        }

        var correct = correctness.Count(item => item.Value);
        var score = Math.Round(correct * input.MaxScore / questions.Count, 2, MidpointRounding.AwayFromZero);
        return new GradeOutcome(score, correct, questions.Count, correctness);
    }

    private static bool IsCorrect(QuizAnswerKey question, string? answer)
    {
        if (string.IsNullOrWhiteSpace(answer)) return false;

        if (QuestionTypes.IsFillBlank(question.QuestionType))
        {
            var given = Normalize(answer);
            return (question.CorrectText ?? "")
                .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(expected => string.Compare(Normalize(expected), given, CultureInfo.InvariantCulture, CompareOptions.IgnoreCase) == 0);
        }

        return string.Equals(answer.Trim(), question.CorrectAnswer?.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    private static string Normalize(string value) => Whitespace().Replace(value.Trim(), " ");

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
