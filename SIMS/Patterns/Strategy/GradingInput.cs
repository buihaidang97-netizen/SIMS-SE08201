namespace SIMS.Patterns.Strategy;

// [STRATEGY PATTERN - DỮ LIỆU ĐẦU VÀO] dùng chung 1 kiểu cho mọi grader để GradingService gọi đồng nhất.
//   MaxScore    : thang điểm của bài (vd 10)
//   ManualScore : điểm GV nhập (chỉ EssayGrader dùng)
//   Questions   : đáp án đúng các câu (chỉ QuizGrader dùng)
//   Answers     : câu trả lời của SV, khóa = QuestionId (chỉ QuizGrader dùng)

/// <summary>
/// Dữ liệu chung đưa vào mọi grader. Tự luận dùng ManualScore do giảng viên nhập;
/// trắc nghiệm dùng đáp án đúng (Questions) và câu trả lời của sinh viên (Answers, khóa là QuestionId).
/// </summary>
public sealed record GradingInput(
    double MaxScore,
    double? ManualScore = null,
    IReadOnlyList<QuizAnswerKey>? Questions = null,
    IReadOnlyDictionary<int, string?>? Answers = null);
