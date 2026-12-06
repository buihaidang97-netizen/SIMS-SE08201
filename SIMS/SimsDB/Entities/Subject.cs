namespace SIMS.SimsDB.Entities;

public class Subject
{
    public int SubjectId { get; set; }
    public int MajorId { get; set; }
    public int? PrerequisiteId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int Credits { get; set; }
    public string? Description { get; set; }
}
