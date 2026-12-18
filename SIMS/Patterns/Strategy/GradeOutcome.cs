namespace SIMS.Patterns.Strategy;

// [STRATEGY PATTERN - KẾT QUẢ CHẤM] mọi grader đều trả về kiểu này.
// Score: điểm cuối cùng; CorrectCount/QuestionCount: số câu đúng / tổng câu (chỉ quiz);
// Correctness: QuestionId -> đúng/sai (chỉ quiz, để tô màu phần xem lại bài).
// "record" = kiểu dữ liệu bất biến, so sánh theo giá trị.

/// <summary>
/// Kết quả chấm. Correctness chỉ có với quiz (QuestionId → đúng/sai) để hiển thị phần xem lại bài làm.
/// </summary>
public sealed record GradeOutcome(double Score, int? CorrectCount = null, int? QuestionCount = null,
    IReadOnlyDictionary<int, bool>? Correctness = null);
