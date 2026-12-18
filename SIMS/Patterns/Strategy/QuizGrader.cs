using System.Globalization;
using System.Text.RegularExpressions;
using SIMS.Models;

namespace SIMS.Patterns.Strategy;

// ============================================================================
// [STRATEGY PATTERN - CHIẾN LƯỢC CỤ THỂ #2: CHẤM QUIZ TỰ ĐỘNG]
// Vai trò trong pattern: "Concrete Strategy" - cài đặt interface IAssignmentGrader.
// Được GradingService.Grade() chọn khi Assignment.Type == "Quiz" (so không phân biệt hoa thường).
// Được dùng khi: SV nộp quiz (SubmissionService.SubmitQuizAsync), SV/GV xem lại bài quiz (để biết câu đúng/sai).
// CÔNG THỨC: điểm = số câu đúng × MaxScore / tổng số câu, làm tròn 2 chữ số.
//   Vd: đúng 3/4 câu, thang 10 -> 3 × 10 / 4 = 7.5
// ============================================================================

/// <summary>
/// Chấm trắc nghiệm tự động: điểm = số câu đúng / tổng số câu × MaxScore (làm tròn 2 chữ số).
/// Câu A–D so khớp chữ cái; câu điền khuyết bỏ khoảng trắng thừa, không phân biệt hoa thường,
/// chấp nhận bất kỳ đáp án nào trong CorrectText (cách nhau bởi |).
/// </summary>
// sealed: không cho kế thừa; partial: cần cho [GeneratedRegex] (Regex sinh code lúc biên dịch).
public sealed partial class QuizGrader : IAssignmentGrader
{
    // Khóa để GradingService nhận ra grader này phụ trách loại "Quiz".
    public string AssignmentType => AssignmentTypes.Quiz;

    public GradeOutcome Grade(GradingInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        // Danh sách đáp án đúng của các câu hỏi.
        var questions = input.Questions ?? [];
        // Không có câu hỏi -> không chia cho 0 được -> báo lỗi.
        if (questions.Count == 0)
            throw new InvalidOperationException("Bài trắc nghiệm chưa có câu hỏi nên không thể chấm.");

        // Câu trả lời của SV: khóa = QuestionId, giá trị = "A"/"B"... hoặc chữ điền khuyết.
        var answers = input.Answers ?? new Dictionary<int, string?>();
        // Kết quả từng câu: QuestionId -> đúng/sai (dùng để tô xanh/đỏ ở phần xem lại).
        var correctness = new Dictionary<int, bool>(questions.Count);
        foreach (var question in questions)
        {
            // Không có câu trả lời -> answer = null -> tính SAI.
            answers.TryGetValue(question.QuestionId, out var answer);
            correctness[question.QuestionId] = IsCorrect(question, answer);
        }

        // Đếm số câu đúng và tính điểm. AwayFromZero: 0.125 -> 0.13 (làm tròn kiểu thông thường).
        var correct = correctness.Count(item => item.Value);
        var score = Math.Round(correct * input.MaxScore / questions.Count, 2, MidpointRounding.AwayFromZero);
        return new GradeOutcome(score, correct, questions.Count, correctness);
    }

    // KIỂM TRA 1 CÂU ĐÚNG HAY SAI.
    private static bool IsCorrect(QuizAnswerKey question, string? answer)
    {
        // Bỏ trống -> sai.
        if (string.IsNullOrWhiteSpace(answer)) return false;

        // Câu ĐIỀN KHUYẾT: chuẩn hóa khoảng trắng, không phân biệt hoa/thường, khớp 1 trong các đáp án "a | b | c" là đúng.
        if (QuestionTypes.IsFillBlank(question.QuestionType))
        {
            var given = Normalize(answer);
            return (question.CorrectText ?? "")
                .Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(expected => string.Compare(Normalize(expected), given, CultureInfo.InvariantCulture, CompareOptions.IgnoreCase) == 0);
        }

        // Câu A-D (mcq / code_reading): so chữ cái đáp án, không phân biệt hoa/thường.
        return string.Equals(answer.Trim(), question.CorrectAnswer?.Trim(), StringComparison.OrdinalIgnoreCase);
    }

    // Gộp nhiều khoảng trắng liên tiếp thành 1 (vd "public   static" -> "public static").
    private static string Normalize(string value) => Whitespace().Replace(value.Trim(), " ");

    // Regex "\s+" = 1 hoặc nhiều ký tự trắng.
    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
