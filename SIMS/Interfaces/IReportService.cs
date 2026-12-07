using SIMS.Models;

namespace SIMS.Interfaces;

/// <summary>Thống kê & báo cáo: Admin xem toàn trường, giảng viên xem lớp mình; xuất file qua Factory.</summary>
public interface IReportService
{
    Task<ReportPageViewModel> GetPageAsync(int actorId, bool isAdmin, ReportFilter filter);

    /// <summary>Xuất tab đang chọn theo định dạng; định dạng lạ ném NotSupportedException.</summary>
    Task<ReportFile> ExportAsync(int actorId, bool isAdmin, ReportFilter filter, string? format);
}
