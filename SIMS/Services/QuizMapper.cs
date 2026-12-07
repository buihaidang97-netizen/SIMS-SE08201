using SIMS.Models;
using SIMS.Patterns.Strategy;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

/// <summary>Chuyển câu hỏi/câu trả lời quiz giữa Entity, đầu vào grader và ViewModel hiển thị.</summary>
internal static class QuizMapper
{
    public static List<QuizAnswerKey> Keys(IEnumerable<Question> questions) =>
        questions.Select(q => new QuizAnswerKey(q.QuestionId, q.QuestionType, q.CorrectAnswer, q.CorrectText)).ToList();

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
            Number = index + 1,
            Content = q.Content,
            QuestionType = q.QuestionType,
            Options = QuestionTypes.IsFillBlank(q.QuestionType) ? [] : Options(q),
            Answer = answers != null && answers.TryGetValue(q.QuestionId, out var answer) ? answer : null,
            IsCorrect = reveal && correctness != null && correctness.TryGetValue(q.QuestionId, out var ok) ? ok : null,
            CorrectAnswer = reveal ? q.CorrectAnswer : null,
            CorrectText = reveal ? q.CorrectText : null,
            Explanation = reveal ? q.Explanation : null
        }).ToList();

    private static List<(string Key, string Text)> Options(Question q) =>
        new[] { ("A", q.OptionA), ("B", q.OptionB), ("C", q.OptionC), ("D", q.OptionD) }
            .Where(o => !string.IsNullOrWhiteSpace(o.Item2))
            .Select(o => (o.Item1, o.Item2!))
            .ToList();
}
