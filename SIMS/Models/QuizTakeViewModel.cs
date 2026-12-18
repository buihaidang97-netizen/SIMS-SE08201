namespace SIMS.Models;

// [VIEWMODEL TRANG LÀM QUIZ] -> Views/Submission/Quiz.cshtml. Câu hỏi KHÔNG chứa đáp án đúng.
public sealed class QuizTakeViewModel
{
    public required AssignmentDetailDto Assignment { get; init; }
    public IReadOnlyList<QuizQuestionViewModel> Questions { get; init; } = [];

    /// <summary>Câu trả lời đã chọn khi phải hiển thị lại form (QuestionId → đáp án).</summary>
    public IReadOnlyDictionary<int, string?> Answers { get; init; } = new Dictionary<int, string?>();
}
