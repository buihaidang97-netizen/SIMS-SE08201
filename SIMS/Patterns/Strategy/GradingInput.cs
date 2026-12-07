namespace SIMS.Patterns.Strategy;

/// <summary>
/// Dữ liệu chung đưa vào mọi grader. Tự luận dùng ManualScore do giảng viên nhập;
/// trắc nghiệm dùng đáp án đúng (Questions) và câu trả lời của sinh viên (Answers, khóa là QuestionId).
/// </summary>
public sealed record GradingInput(
    double MaxScore,
    double? ManualScore = null,
    IReadOnlyList<QuizAnswerKey>? Questions = null,
    IReadOnlyDictionary<int, string?>? Answers = null);
