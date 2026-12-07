using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Teacher;

/// <summary>
/// Lớp phụ trách của giảng viên + điểm danh ngay trong trang chi tiết. Tên TeacherClass để không trùng route
/// với Admin/ClassController. Board/SaveAttendance trả partial _Board cho JS thay bảng (không tải lại trang);
/// lỗi trả JSON { message } kèm mã HTTP để JS hiện thông báo.
/// </summary>
[Authorize(Roles = Roles.Teacher)]
public class TeacherClassController : Controller
{
    private readonly ITeacherClassService _classes;

    public TeacherClassController(ITeacherClassService classes)
    {
        _classes = classes;
    }

    private int TeacherId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Index(string? q, int? major) => View(await _classes.GetListAsync(TeacherId, q, major));

    [HttpGet]
    public async Task<IActionResult> Details(int id, int? session)
    {
        var outcome = await _classes.GetDetailAsync(TeacherId, id, session);
        switch (outcome.Result)
        {
            case TeacherClassResult.NotFound:
                return NotFound();
            case TeacherClassResult.Forbidden:
                return Forbid();
        }
        ViewData["Warning"] = outcome.Message;
        return View(outcome.Data);
    }

    /// <summary>Nạp phiếu của buổi khác (bấm buổi trong danh sách) – trả partial, không tải lại trang.</summary>
    [HttpGet]
    public async Task<IActionResult> Board(int id, int? session) => Respond(await _classes.GetDetailAsync(TeacherId, id, session), isSave: false);

    /// <summary>Lưu cả phiếu 1 lần (qua IAttendanceService của Ngọc) rồi trả bảng đã làm mới.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveAttendance(TeacherAttendanceForm form) => Respond(await _classes.SaveAttendanceAsync(TeacherId, form), isSave: true);

    private IActionResult Respond(TeacherClassOutcome<TeacherClassDetailViewModel> outcome, bool isSave)
    {
        var status = outcome.Result switch
        {
            TeacherClassResult.Success => StatusCodes.Status200OK,
            TeacherClassResult.NotFound => StatusCodes.Status404NotFound,
            TeacherClassResult.Forbidden => StatusCodes.Status403Forbidden,
            TeacherClassResult.SessionLocked => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status422UnprocessableEntity
        };
        if (status != StatusCodes.Status200OK)
            return StatusCode(status, new { message = outcome.Message ?? DefaultMessage(outcome.Result) });

        ViewData[isSave ? "Success" : "Warning"] = outcome.Message;
        return PartialView("_Board", outcome.Data);
    }

    private static string DefaultMessage(TeacherClassResult result) => result switch
    {
        TeacherClassResult.NotFound => "Không tìm thấy lớp hoặc buổi học.",
        TeacherClassResult.Forbidden => "Bạn không phụ trách lớp này.",
        _ => "Không thể lưu điểm danh. Hãy tải lại và thử lại."
    };
}
