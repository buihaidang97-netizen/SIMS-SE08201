namespace SIMS.SimsDB.Entities;

public class Assignment
{
    public int AssignmentId { get; set; }
    public int ClassId { get; set; }
    public string Title { get; set; } = "";
    public string Type { get; set; } = "Essay";
    // Số thực để thang điểm và điểm quiz tự chấm có phần lẻ (vd 7.5 / 10).
    public double MaxScore { get; set; }
    public DateTime Deadline { get; set; }
    public string? Description { get; set; }
    public string? AttachmentPath { get; set; }
    public DateTime? GradesPublishedAt { get; set; }
    public bool ShowAnswers { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.Now;
}
