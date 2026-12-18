using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Admin;

// ============================================================================
// [CONTROLLER BÁO CÁO - THỐNG KÊ]  URL gốc: /Report
// Tính năng:
//   1. Index  (GET /Report?Tab=grades&ClassId=..&From=..&To=..)  -> Trang báo cáo: thẻ thống kê, biểu đồ, bảng
//      Tab: Điểm số / Chuyên cần (cả Admin và GV) + Khóa học / Người dùng (chỉ Admin)
//   2. Export (GET /Report/Export?format=csv|pdf&...)            -> XUẤT FILE CSV/PDF (dùng FACTORY PATTERN)
// Admin xem TOÀN TRƯỜNG, GV chỉ xem LỚP MÌNH (lọc trong ReportService/ReportRepository).
// Nghiệp vụ: SIMS/Services/ReportService.cs ; View: SIMS/Views/Report/Index.cshtml ; biểu đồ: wwwroot/js/report-charts.js
// ============================================================================

/// <summary>Thống kê & báo cáo: Admin toàn trường, giảng viên lớp mình. Xuất CSV/PDF qua Factory.</summary>
// SV không vào được (403).
[Authorize(Roles = Roles.Admin + "," + Roles.Teacher)]
public class ReportController : CourseworkControllerBase
{
    private readonly IReportService _reports;

    public ReportController(IReportService reports)
    {
        _reports = reports;
    }

    // ---------------- [1] TRANG BÁO CÁO ----------------
    // [FromQuery] ReportFilter: bind tab, lớp, môn, khoảng ngày... từ URL.
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] ReportFilter filter)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        return View(await _reports.GetPageAsync(actorId, User.IsInRole(Roles.Admin), filter));
    }

    // ---------------- [2] XUẤT CSV / PDF ----------------
    // Xuất đúng tab + bộ lọc đang xem. format = "csv" hoặc "pdf".
    [HttpGet]
    public async Task<IActionResult> Export([FromQuery] ReportFilter filter, string? format)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        try
        {
            // ReportService gọi ReportExporterFactory.Create(format) để lấy đúng exporter.
            var file = await _reports.ExportAsync(actorId, User.IsInRole(Roles.Admin), filter, format);
            // Trả file về trình duyệt để tải (Content-Disposition: attachment).
            return File(file.Content, file.ContentType, file.FileName);
        }
        catch (NotSupportedException ex)
        {
            // Định dạng lạ (vd format=xml) -> HTTP 400 Bad Request.
            return BadRequest(ex.Message);
        }
    }
}
