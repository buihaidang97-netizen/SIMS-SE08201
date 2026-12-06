namespace SIMS.SimsDB.Entities;

// Câu trả lời của sinh viên cho từng câu hỏi quiz.
public class SubmissionDetail
{
    public int DetailId { get; set; }
    public int SubmissionId { get; set; }
    public int QuestionId { get; set; }
    public string? SelectedOption { get; set; }
    public string? AnswerText { get; set; }
}
