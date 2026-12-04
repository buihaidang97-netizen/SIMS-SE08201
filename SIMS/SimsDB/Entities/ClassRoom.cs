namespace SIMS.SimsDB.Entities;

public class ClassRoom
{
    public int ClassId { get; set; }
    public int SubjectId { get; set; }
    public int? TeacherId { get; set; }
    public string Code { get; set; } = "";
    public int Capacity { get; set; }
    public string Semester { get; set; } = "";
}
