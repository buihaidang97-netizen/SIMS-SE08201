using SIMS.Models;

namespace SIMS.Interfaces;

public interface ITeacherClassService
{
    /// <summary>
    /// Lớp do giảng viên phụ trách, lọc theo từ khóa (mã lớp / mã môn / tên môn), ngành và bộ lọc nhanh
    /// (Đang dạy / Chưa mở / Có lịch hôm nay). Số lớp từng bộ lọc nhanh tính sau khi lọc từ khóa + ngành.
    /// </summary>
    Task<TeacherClassListViewModel> GetListAsync(int teacherId, string? search, int? majorFilter,
        TeacherClassQuickFilter quickFilter = TeacherClassQuickFilter.All);

    /// <summary>Thông tin lớp: thống kê, sinh viên + tổng chuyên cần, các buổi học. Lớp của GV khác → Forbidden.</summary>
    Task<TeacherClassOutcome<TeacherClassDetailViewModel>> GetDetailAsync(int teacherId, int classId);
}
