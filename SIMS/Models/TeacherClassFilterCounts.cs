namespace SIMS.Models;

/// <summary>Số lớp của từng bộ lọc nhanh, tính trên kết quả đã lọc theo từ khóa + ngành.</summary>
public sealed record TeacherClassFilterCounts(int All, int Teaching, int NotStarted, int Today)
{
    public int For(TeacherClassQuickFilter filter) => filter switch
    {
        TeacherClassQuickFilter.Teaching => Teaching,
        TeacherClassQuickFilter.NotStarted => NotStarted,
        TeacherClassQuickFilter.Today => Today,
        _ => All
    };
}
