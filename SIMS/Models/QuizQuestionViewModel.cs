namespace SIMS.Models;

// [VIEWMODEL 1 CÂU QUIZ] Dùng cho trang làm quiz (Views/Submission/Quiz.cshtml) và phần xem lại (_QuizReview.cshtml).
// Answer = câu SV trả lời; IsCorrect/CorrectAnswer/CorrectText/Explanation chỉ có giá trị khi được phép xem (QuizMapper reveal).
/// <summary>
/// Câu hỏi hiển thị khi làm quiz hoặc xem lại. Đáp án đúng/giải thích chỉ được điền khi được phép xem.
/// </summary>
public sealed class QuizQuestionViewModel
{
    public int QuestionId { get; init; }
    public int Number { get; init; }
    public string Content { get; init; } = "";
    public string QuestionType { get; init; } = QuestionTypes.MultipleChoice;
    public IReadOnlyList<(string Key, string Text)> Options { get; init; } = [];
    public string? Answer { get; init; }
    public bool? IsCorrect { get; init; }
    public string? CorrectAnswer { get; init; }
    public string? CorrectText { get; init; }
    public string? Explanation { get; init; }

    public bool IsFillBlank => QuestionTypes.IsFillBlank(QuestionType);
}
