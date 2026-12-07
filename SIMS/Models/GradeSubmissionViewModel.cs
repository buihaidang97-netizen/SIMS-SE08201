namespace SIMS.Models;

public sealed class GradeSubmissionViewModel
{
    public required AssignmentDetailDto Assignment { get; init; }
    public required SubmissionInfoDto Submission { get; init; }
    public IReadOnlyList<QuizQuestionViewModel> Review { get; init; } = [];
    public int? PreviousSubmissionId { get; init; }
    public int? NextSubmissionId { get; init; }
    public GradeFormViewModel Form { get; init; } = new();
}
