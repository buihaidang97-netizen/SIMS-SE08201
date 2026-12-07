namespace SIMS.Models;

/// <summary>Bộ lọc nhanh trang Quản lý chuyên ngành.</summary>
public enum MajorQuickFilter
{
    All,
    /// <summary>Có ít nhất 1 sinh viên thuộc ngành.</summary>
    HasStudents,
    /// <summary>Chưa có môn học nào.</summary>
    NoSubjects,
    /// <summary>Chưa có môn và chưa có sinh viên (xóa được).</summary>
    Empty
}
