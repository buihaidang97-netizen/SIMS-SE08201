namespace SIMS.SimsDB.Entities;

// Câu hỏi của bài quiz: mcq (A-D) hoặc điền khuyết (CorrectText, nhiều đáp án cách nhau bởi |).
public class Question
{
    public int QuestionId { get; set; }
    public int AssignmentId { get; set; }
    public string Content { get; set; } = "";
    public string QuestionType { get; set; } = "mcq";
    public string? OptionA { get; set; }
    public string? OptionB { get; set; }
    public string? OptionC { get; set; }
    public string? OptionD { get; set; }
    public string? CorrectAnswer { get; set; }
    public string? Explanation { get; set; }
    public string? CorrectText { get; set; }
}
