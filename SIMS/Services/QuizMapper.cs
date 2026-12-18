using SIMS.Models;
using SIMS.Patterns.Strategy;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

// ============================================================================
// [CHUYỂN ĐỔI DỮ LIỆU QUIZ]  - gom các phép chuyển đổi vào 1 chỗ (DRY), dùng ở AssignmentService, SubmissionService, GradingService.
//   - Keys        : entity Question -> QuizAnswerKey (đáp án để QuizGrader chấm)
//   - Answers     : SubmissionDetail (câu trả lời đã lưu) -> Dictionary<QuestionId, đáp án>
//   - ToViewModels: Question -> QuizQuestionViewModel để hiển thị.
//                   reveal = false (SV đang làm bài) -> KHÔNG đưa đáp án đúng ra HTML -> chống gian lận xem source.
// ============================================================================

/// <summary>Chuyển câu hỏi/câu trả lời quiz giữa Entity, đầu vào grader và ViewModel hiển thị.</summary>
internal static class QuizMapper
{
    // Lấy phần đáp án của mỗi câu (để chấm).
    public static List<QuizAnswerKey> Keys(IEnumerable<Question> questions) =>
        questions.Select(q => new QuizAnswerKey(q.QuestionId, q.QuestionType, q.CorrectAnswer, q.CorrectText)).ToList();

    // Câu trả lời đã lưu: câu A-D lấy SelectedOption, câu điền khuyết lấy AnswerText.
    public static Dictionary<int, string?> Answers(IEnumerable<SubmissionDetail> details) =>
        details.GroupBy(d => d.QuestionId).ToDictionary(g => g.Key, g => g.First().SelectedOption ?? g.First().AnswerText);

    /// <summary>
    /// reveal = true mới điền đáp án đúng, giải thích và đúng/sai; khi làm bài thì answers/correctness để null.
    /// </summary>
    public static List<QuizQuestionViewModel> ToViewModels(IReadOnlyList<Question> questions,
        IReadOnlyDictionary<int, string?>? answers = null, IReadOnlyDictionary<int, bool>? correctness = null, bool reveal = false) =>
        questions.Select((q, index) => new QuizQuestionViewModel
        {
            QuestionId = q.QuestionId,
            // Số thứ tự câu hiển thị (Câu 1, Câu 2...).
            Number = index + 1,
            Content = q.Content,
            QuestionType = q.QuestionType,
            // Câu điền khuyết không có phương án.
            Options = QuestionTypes.IsFillBlank(q.QuestionType) ? [] : Options(q),
            // Câu trả lời của SV (nếu có).
            Answer = answers != null && answers.TryGetValue(q.QuestionId, out var answer) ? answer : null,
            // Đúng/sai - chỉ khi reveal.
            IsCorrect = reveal && correctness != null && correctness.TryGetValue(q.QuestionId, out var ok) ? ok : null,
            // Đáp án đúng + giải thích - chỉ khi reveal.
            CorrectAnswer = reveal ? q.CorrectAnswer : null,
            CorrectText = reveal ? q.CorrectText : null,
            Explanation = reveal ? q.Explanation : null
        }).ToList();

    // Danh sách phương án A-D có nội dung (bỏ phương án trống).
    private static List<(string Key, string Text)> Options(Question q) =>
        new[] { ("A", q.OptionA), ("B", q.OptionB), ("C", q.OptionC), ("D", q.OptionD) }
            .Where(o => !string.IsNullOrWhiteSpace(o.Item2))
            .Select(o => (o.Item1, o.Item2!))
            .ToList();
}
