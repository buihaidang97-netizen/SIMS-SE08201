// dùng thư viện kiểm tra dữ liệu nhập
using System.ComponentModel.DataAnnotations;

// khai báo namespace model
namespace SIMS.Models;

// dữ liệu một câu hỏi trên form giao bài trắc nghiệm
public sealed class QuestionFormViewModel
{
    // nội dung câu hỏi tối đa 4000 ký tự
    [StringLength(4000, ErrorMessage = "Nội dung câu hỏi tối đa 4000 ký tự")]
    // nội dung câu hỏi
    public string? Content { get; set; }

    // loại câu hỏi: trắc nghiệm, đọc hiểu code, điền khuyết
    public string QuestionType { get; set; } = QuestionTypes.MultipleChoice;

    // phương án A
    [StringLength(191)] public string? OptionA { get; set; }
    // phương án B
    [StringLength(191)] public string? OptionB { get; set; }
    // phương án C
    [StringLength(191)] public string? OptionC { get; set; }
    // phương án D
    [StringLength(191)] public string? OptionD { get; set; }

    // đáp án đúng (A, B, C hoặc D)
    public string? CorrectAnswer { get; set; }

    // đáp án điền khuyết tối đa 500 ký tự
    [StringLength(500, ErrorMessage = "Đáp án điền khuyết tối đa 500 ký tự")]
    // đáp án đúng của câu điền khuyết
    public string? CorrectText { get; set; }

    // giải thích tối đa 2000 ký tự
    [StringLength(2000, ErrorMessage = "Giải thích tối đa 2000 ký tự")]
    // giải thích đáp án
    public string? Explanation { get; set; }

    // chuyển câu hỏi trên form thành dữ liệu câu hỏi gửi cho service
    public QuestionInput ToInput() => new(Content, QuestionType, OptionA, OptionB, OptionC, OptionD, CorrectAnswer, CorrectText, Explanation);
}
