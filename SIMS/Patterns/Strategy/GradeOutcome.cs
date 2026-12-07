namespace SIMS.Patterns.Strategy;

/// <summary>
/// Kết quả chấm. Correctness chỉ có với quiz (QuestionId → đúng/sai) để hiển thị phần xem lại bài làm.
/// </summary>
public sealed record GradeOutcome(double Score, int? CorrectCount = null, int? QuestionCount = null,
    IReadOnlyDictionary<int, bool>? Correctness = null);
