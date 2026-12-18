namespace SIMS.Patterns.Strategy;

// [STRATEGY PATTERN - ĐÁP ÁN 1 CÂU QUIZ] được tạo từ entity Question bằng QuizMapper.Keys().
// Chỉ chứa phần cần để chấm (không có nội dung câu hỏi) -> QuizGrader không phụ thuộc vào entity DB.

/// <summary>Đáp án đúng của một câu quiz: CorrectAnswer (A–D) hoặc CorrectText (điền khuyết, nhiều đáp án cách nhau bởi |).</summary>
public sealed record QuizAnswerKey(int QuestionId, string QuestionType, string? CorrectAnswer, string? CorrectText);
