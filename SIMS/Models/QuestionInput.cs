// khai báo namespace model
namespace SIMS.Models;

// dữ liệu một câu hỏi trắc nghiệm gửi từ form
public sealed record QuestionInput(
    // nội dung câu hỏi
    string? Content,
    // loại câu hỏi
    string? QuestionType,
    // phương án A
    string? OptionA,
    // phương án B
    string? OptionB,
    // phương án C
    string? OptionC,
    // phương án D
    string? OptionD,
    // đáp án đúng (A-D)
    string? CorrectAnswer,
    // đáp án đúng của câu điền khuyết
    string? CorrectText,
    // giải thích đáp án
    string? Explanation);
