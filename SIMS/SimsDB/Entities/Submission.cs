namespace SIMS.SimsDB.Entities;

public class Submission
{
    public int SubmissionId { get; set; }
    public int AssignmentId { get; set; }
    public int UserId { get; set; }
    public string Content { get; set; } = "";
    public DateTime SubmittedAt { get; set; } = DateTime.Now;
    public double? Score { get; set; }
    public string? SubmitFilePath { get; set; }
    public string? GradedCanvasPath { get; set; }
    public string? OtherFilePath { get; set; }
    public string? Feedback { get; set; }
    public DateTime? GradedAt { get; set; }
}
