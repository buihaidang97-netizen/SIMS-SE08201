using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Teacher;

/// <summary>
/// Lớp phụ trách của giảng viên (danh sách + chi tiết theo prototype). Tên TeacherClass để không trùng route với
/// Admin/ClassController. Bấm một buổi trong trang chi tiết sẽ sang trang Điểm danh của Ngọc (/Attendance).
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
    public async Task<IActionResult> Details(int id)
    {
        var outcome = await _classes.GetDetailAsync(TeacherId, id);
        return outcome.Result switch
        {
            TeacherClassResult.NotFound => NotFound(),
            TeacherClassResult.Forbidden => Forbid(),
            _ => View(outcome.Data)
        };
    }
}
