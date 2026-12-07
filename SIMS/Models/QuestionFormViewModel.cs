using System.ComponentModel.DataAnnotations;

namespace SIMS.Models;

public sealed class QuestionFormViewModel
{
    [StringLength(4000, ErrorMessage = "Nội dung câu hỏi tối đa 4000 ký tự")]
    public string? Content { get; set; }

    public string QuestionType { get; set; } = QuestionTypes.MultipleChoice;

    [StringLength(191)] public string? OptionA { get; set; }
    [StringLength(191)] public string? OptionB { get; set; }
    [StringLength(191)] public string? OptionC { get; set; }
    [StringLength(191)] public string? OptionD { get; set; }

    public string? CorrectAnswer { get; set; }

    [StringLength(500, ErrorMessage = "Đáp án điền khuyết tối đa 500 ký tự")]
    public string? CorrectText { get; set; }

    [StringLength(2000, ErrorMessage = "Giải thích tối đa 2000 ký tự")]
    public string? Explanation { get; set; }

    public QuestionInput ToInput() => new(Content, QuestionType, OptionA, OptionB, OptionC, OptionD, CorrectAnswer, CorrectText, Explanation);
}
