namespace SIMS.SimsDB.Entities;

// Học liệu do giảng viên đăng tải theo môn.
public class Material
{
    public int MaterialId { get; set; }
    public int SubjectId { get; set; }
    public int UserId { get; set; }
    public string Title { get; set; } = "";
    public string FilePath { get; set; } = "";
    public string? Description { get; set; }
}
