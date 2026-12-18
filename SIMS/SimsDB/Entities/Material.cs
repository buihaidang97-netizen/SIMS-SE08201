namespace SIMS.SimsDB.Entities;

// [ENTITY HỌC LIỆU] - ánh xạ bảng "materials". Gắn với MÔN (SubjectId) nên mọi lớp của môn đều thấy.
// Học liệu do giảng viên đăng tải theo môn.
public class Material
{
    public int MaterialId { get; set; }
    // Khóa ngoại -> môn học.
    public int SubjectId { get; set; }
    // Khóa ngoại -> giảng viên đăng (chỉ người này được xóa).
    public int UserId { get; set; }
    public string Title { get; set; } = "";
    // Đường dẫn tương đối trong App_Data/uploads/materials/.
    public string FilePath { get; set; } = "";
    public string? Description { get; set; }
}
