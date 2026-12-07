namespace SIMS.Models;

public sealed class AssignmentDetailsViewModel
{
    public required AssignmentDetailDto Assignment { get; init; }
    public required AssignmentCountsDto Counts { get; init; }
    public IReadOnlyList<QuizQuestionViewModel> Questions { get; init; } = [];
    public bool CanManage { get; init; }
}
