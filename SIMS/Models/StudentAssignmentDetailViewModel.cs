namespace SIMS.Models;

// [VIEWMODEL CHI TIẾT BÀI TẬP PHÍA SV] -> Views/Submission/Details.cshtml (tạo ở SubmissionService.GetDetailAsync).
// ScoreVisible: điểm đã được phép xem chưa (quiz: ngay; tự luận: sau khi công bố).
public sealed class StudentAssignmentDetailViewModel
{
    public required AssignmentDetailDto Assignment { get; init; }
    public SubmissionInfoDto? Submission { get; init; }
    public bool ScoreVisible { get; init; }
    public bool IsEnrolled { get; init; }

    /// <summary>Còn hạn, đang học lớp và (tự luận) chưa được chấm — được nộp hoặc nộp lại.</summary>
    public bool CanSubmit { get; init; }
    public int QuestionCount { get; init; }

    /// <summary>Phần xem lại quiz; đáp án đúng/giải thích chỉ có khi bài cho phép xem (ShowAnswers).</summary>
    public IReadOnlyList<QuizQuestionViewModel> Review { get; init; } = [];
    public EssaySubmitViewModel Form { get; init; } = new();
}
