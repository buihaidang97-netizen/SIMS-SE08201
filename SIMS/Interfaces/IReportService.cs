using SIMS.Models;

namespace SIMS.Interfaces;

// [INTERFACE SERVICE BÁO CÁO] Cài đặt: SIMS/Services/ReportService.cs ; dùng ở ReportController.
// Controller phụ thuộc interface (không phụ thuộc class cụ thể) -> nguyên tắc DIP, dễ test.

/// <summary>Thống kê & báo cáo: Admin xem toàn trường, giảng viên xem lớp mình; xuất file qua Factory.</summary>
public interface IReportService
{
    // Dữ liệu cho trang /Report (thẻ thống kê, biểu đồ, bảng theo tab).
    Task<ReportPageViewModel> GetPageAsync(int actorId, bool isAdmin, ReportFilter filter);

    /// <summary>Xuất tab đang chọn theo định dạng; định dạng lạ ném NotSupportedException.</summary>
    Task<ReportFile> ExportAsync(int actorId, bool isAdmin, ReportFilter filter, string? format);
}
