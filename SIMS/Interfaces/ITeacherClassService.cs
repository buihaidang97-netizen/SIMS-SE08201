using SIMS.Models;

namespace SIMS.Interfaces;

public interface ITeacherClassService
{
    /// <summary>Lớp do giảng viên phụ trách, lọc theo từ khóa (mã lớp / mã môn / tên môn) và ngành.</summary>
    Task<TeacherClassListViewModel> GetListAsync(int teacherId, string? search, int? majorFilter);

    /// <summary>Chi tiết lớp + phiếu điểm danh buổi <paramref name="sessionId"/> (null = buổi mặc định).</summary>
    Task<TeacherClassOutcome<TeacherClassDetailViewModel>> GetDetailAsync(int teacherId, int classId, int? sessionId);

    /// <summary>Lưu cả phiếu điểm danh 1 lần qua IAttendanceService của Ngọc; thành công trả dữ liệu mới của trang.</summary>
    Task<TeacherClassOutcome<TeacherClassDetailViewModel>> SaveAttendanceAsync(int teacherId, TeacherAttendanceForm form);
}
