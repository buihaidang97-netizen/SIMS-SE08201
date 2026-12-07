namespace SIMS.Patterns.Strategy;

/// <summary>Đáp án đúng của một câu quiz: CorrectAnswer (A–D) hoặc CorrectText (điền khuyết, nhiều đáp án cách nhau bởi |).</summary>
public sealed record QuizAnswerKey(int QuestionId, string QuestionType, string? CorrectAnswer, string? CorrectText);
