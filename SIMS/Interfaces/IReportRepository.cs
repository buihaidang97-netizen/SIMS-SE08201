using SIMS.Models;

namespace SIMS.Interfaces;

// [INTERFACE REPOSITORY BÁO CÁO] Cài đặt: SIMS/Repositories/ReportRepository.cs
// Mỗi hàm trả dữ liệu cho 1 tab báo cáo: Điểm số, Chuyên cần, Khóa học, Người dùng.

/// <summary>Truy vấn dữ liệu báo cáo; teacherId khác null thì chỉ lấy lớp giảng viên đó phụ trách.</summary>
public interface IReportRepository
{
    // Dữ liệu cho các dropdown lọc (lớp, môn...).
    Task<ReportOptionsDto> GetOptionsAsync(int? teacherId);
    // Tab ĐIỂM SỐ.
    Task<List<GradeReportRow>> GetGradeRowsAsync(ReportFilter filter, int? teacherId);
    // Tab CHUYÊN CẦN.
    Task<List<AttendanceReportRow>> GetAttendanceRowsAsync(ReportFilter filter, int? teacherId);
    // Tab KHÓA HỌC (chỉ Admin nên không có teacherId).
    Task<List<CourseReportRow>> GetCourseRowsAsync(ReportFilter filter);
    // Tab NGƯỜI DÙNG (chỉ Admin).
    Task<List<UserReportRow>> GetUserRowsAsync(ReportFilter filter);
}
