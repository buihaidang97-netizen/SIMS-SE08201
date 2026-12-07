using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers;

/// <summary>Học liệu: giảng viên đăng/xóa của mình, sinh viên xem và tải học liệu môn đang học.</summary>
[Authorize]
public class MaterialController : CourseworkControllerBase
{
    private readonly IMaterialService _materials;

    public MaterialController(IMaterialService materials)
    {
        _materials = materials;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? search, int? subjectId)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        if (User.IsInRole(Roles.Teacher))
            return View("Teacher", await _materials.GetTeacherPageAsync(actorId, search, subjectId));
        if (User.IsInRole(Roles.Student))
            return View("Student", await _materials.GetStudentPageAsync(actorId, search, subjectId));
        return Forbid();
    }

    [HttpPost, Authorize(Roles = Roles.Teacher), ValidateAntiForgeryToken]
    [RequestSizeLimit(22 * 1024 * 1024)]
    public async Task<IActionResult> Upload([Bind(Prefix = "Upload")] MaterialUploadViewModel form)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return RedirectToAction(nameof(Index));
        }

        var result = await WithUploadAsync(form.File, file => _materials.UploadAsync(actorId, form.ClassId, form.Title, form.Description, file));
        Flash(result);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, Authorize(Roles = Roles.Teacher), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        var result = await _materials.DeleteAsync(actorId, id);
        if (result.Code == CourseworkResultCode.Forbidden) return Forbid();
        Flash(result);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Download(int id)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        return FileOrBack(await _materials.OpenAsync(actorId, ActorRole, id), nameof(Index));
    }
}
