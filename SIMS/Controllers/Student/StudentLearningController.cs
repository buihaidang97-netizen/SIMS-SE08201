using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Student;

[Authorize(Roles = Roles.Student)]
[Route("Student")]
public sealed class StudentLearningController(IStudentLearningService service) : Controller
{
    [HttpGet("Attendance")]
    public async Task<IActionResult> History(int? classId, string? search, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || classId <= 0 || search?.Length > 100) return BadRequest();
        var result = await service.HistoryAsync(Actor(), classId, search, cancellationToken);
        return result.Succeeded ? View(result.Data) : Failure(result.Code);
    }

    [HttpGet("Schedule")]
    public async Task<IActionResult> Schedule(DateOnly? week, int? year, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid || year is < 1 or > 9999) return BadRequest();
        if (year is int selectedYear && (week == null || System.Globalization.ISOWeek.GetYear(week.Value.ToDateTime(TimeOnly.MinValue)) != selectedYear))
            week = DateOnly.FromDateTime(System.Globalization.ISOWeek.ToDateTime(selectedYear, 1, DayOfWeek.Monday));
        var result = await service.ScheduleAsync(Actor(), week, cancellationToken);
        return result.Succeeded ? View(result.Data) : Failure(result.Code);
    }

    private int Actor() => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var actor) ? actor : 0;
    private IActionResult Failure(AttendanceResultCode code) => code switch
    {
        AttendanceResultCode.Forbidden => Forbid(),
        AttendanceResultCode.NotFound => NotFound(),
        AttendanceResultCode.InvalidRequest => BadRequest(),
        _ => Problem(statusCode: 503, title: "Không thể tải dữ liệu. Vui lòng thử lại.")
    };
}
