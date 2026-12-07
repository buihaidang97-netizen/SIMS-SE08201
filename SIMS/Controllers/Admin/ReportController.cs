using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Admin;

/// <summary>Thống kê & báo cáo: Admin toàn trường, giảng viên lớp mình. Xuất CSV/PDF qua Factory.</summary>
[Authorize(Roles = Roles.Admin + "," + Roles.Teacher)]
public class ReportController : CourseworkControllerBase
{
    private readonly IReportService _reports;

    public ReportController(IReportService reports)
    {
        _reports = reports;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] ReportFilter filter)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        return View(await _reports.GetPageAsync(actorId, User.IsInRole(Roles.Admin), filter));
    }

    [HttpGet]
    public async Task<IActionResult> Export([FromQuery] ReportFilter filter, string? format)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        try
        {
            var file = await _reports.ExportAsync(actorId, User.IsInRole(Roles.Admin), filter, format);
            return File(file.Content, file.ContentType, file.FileName);
        }
        catch (NotSupportedException ex)
        {
            return BadRequest(ex.Message);
        }
    }
}
