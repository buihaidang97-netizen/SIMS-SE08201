using System.ComponentModel.DataAnnotations;

namespace SIMS.Models;

public sealed class QuizSubmitViewModel
{
    [Range(1, int.MaxValue)]
    public int AssignmentId { get; set; }

    /// <summary>Form gửi Answers[QuestionId]=A..D hoặc chữ điền khuyết.</summary>
    public Dictionary<int, string?> Answers { get; set; } = [];
}
