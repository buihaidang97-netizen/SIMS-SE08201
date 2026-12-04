namespace SIMS.SimsDB.Entities;

public class Assignment
{
    public int AssignmentId { get; set; }
    public int ClassId { get; set; }
    public string Title { get; set; } = "";
    public string Type { get; set; } = "Essay";
    public int MaxScore { get; set; }
    public DateTime Deadline { get; set; }
}
