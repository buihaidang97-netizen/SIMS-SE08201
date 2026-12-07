using SIMS.Models;

namespace SIMS.Interfaces;

/// <summary>Truy vấn dữ liệu báo cáo; teacherId khác null thì chỉ lấy lớp giảng viên đó phụ trách.</summary>
public interface IReportRepository
{
    Task<ReportOptionsDto> GetOptionsAsync(int? teacherId);
    Task<List<GradeReportRow>> GetGradeRowsAsync(ReportFilter filter, int? teacherId);
    Task<List<AttendanceReportRow>> GetAttendanceRowsAsync(ReportFilter filter, int? teacherId);
    Task<List<CourseReportRow>> GetCourseRowsAsync(ReportFilter filter);
    Task<List<UserReportRow>> GetUserRowsAsync(ReportFilter filter);
}
