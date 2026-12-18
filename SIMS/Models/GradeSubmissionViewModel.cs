namespace SIMS.Models;

// [VIEWMODEL TRANG CHẤM 1 BÀI] -> Views/Grading/Submission.cshtml.
// Có bài nộp, phần xem lại quiz, Id bài trước/tiếp (nút "SV trước / SV tiếp") và form chấm điểm.
public sealed class GradeSubmissionViewModel
{
    public required AssignmentDetailDto Assignment { get; init; }
    public required SubmissionInfoDto Submission { get; init; }
    public IReadOnlyList<QuizQuestionViewModel> Review { get; init; } = [];
    public int? PreviousSubmissionId { get; init; }
    public int? NextSubmissionId { get; init; }
    public GradeFormViewModel Form { get; init; } = new();
}
