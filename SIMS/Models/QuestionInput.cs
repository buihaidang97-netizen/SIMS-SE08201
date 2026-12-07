namespace SIMS.Models;

/// <summary>Một câu hỏi quiz gửi từ form, Service kiểm tra và chuẩn hóa trước khi lưu.</summary>
public sealed record QuestionInput(
    string? Content,
    string? QuestionType,
    string? OptionA,
    string? OptionB,
    string? OptionC,
    string? OptionD,
    string? CorrectAnswer,
    string? CorrectText,
    string? Explanation);
