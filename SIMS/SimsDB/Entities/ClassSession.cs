namespace SIMS.SimsDB.Entities;

public class ClassSession
{
    public int SessionId { get; set; }
    public int ClassId { get; set; }
    public DateTime Date { get; set; }
    public string? Topic { get; set; }
}
