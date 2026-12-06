namespace SIMS.SimsDB.Entities;

public class Major
{
    public int MajorId { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
}
