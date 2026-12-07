using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Admin;

/// <summary>Admin xem nhật ký các lần giảng viên sửa phiếu điểm danh đã lưu trước đó (HIẾU).</summary>
[Authorize(Roles = Roles.Admin)]
public class AttendanceEditsController : Controller
{
    private readonly IAttendanceEditLogService _log;

    public AttendanceEditsController(IAttendanceEditLogService log)
    {
        _log = log;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? q) => View(await _log.GetRecentAsync(q));
}
