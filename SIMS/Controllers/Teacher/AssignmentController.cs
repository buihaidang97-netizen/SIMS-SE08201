using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Teacher;

/// <summary>Giảng viên giao bài tự luận/quiz cho lớp mình; Admin chỉ xem danh sách và chi tiết.</summary>
[Authorize(Roles = Roles.Admin + "," + Roles.Teacher)]
public class AssignmentController : CourseworkControllerBase
{
    private readonly IAssignmentService _assignments;

    public AssignmentController(IAssignmentService assignments)
    {
        _assignments = assignments;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] AssignmentFilter filter)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        return View(await _assignments.GetIndexAsync(actorId, User.IsInRole(Roles.Admin), filter));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        var model = await _assignments.GetDetailsAsync(actorId, User.IsInRole(Roles.Admin), id);
        return model == null ? NotFound() : View(model);
    }

    [HttpGet, Authorize(Roles = Roles.Teacher)]
    public async Task<IActionResult> Create(int? classId)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        var model = new AssignmentFormViewModel
        {
            ClassId = classId ?? 0,
            Deadline = DateTime.Today.AddDays(7).AddHours(23).AddMinutes(59),
            Classes = await _assignments.GetTeacherClassesAsync(actorId)
        };
        return View("Form", model);
    }

    [HttpPost, Authorize(Roles = Roles.Teacher), ValidateAntiForgeryToken]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> Create(AssignmentFormViewModel form, CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        form.AssignmentId = null;
        if (!ModelState.IsValid) return await Redisplay(actorId, form);

        var result = await WithUploadAsync(form.Attachment,
            file => _assignments.CreateAsync(actorId, form.ToRequest(), file, cancellationToken));
        if (!result.Succeeded)
        {
            if (result.Code == CourseworkResultCode.Forbidden) return Forbid();
            ModelState.AddModelError("", result.Message ?? "Không lưu được bài tập.");
            return await Redisplay(actorId, form);
        }

        Flash(result);
        return RedirectToAction(nameof(Details), new { id = result.Id });
    }

    [HttpGet, Authorize(Roles = Roles.Teacher)]
    public async Task<IActionResult> Edit(int id)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        var model = await _assignments.GetEditFormAsync(actorId, id);
        return model == null ? NotFound() : View("Form", model);
    }

    [HttpPost, Authorize(Roles = Roles.Teacher), ValidateAntiForgeryToken]
    [RequestSizeLimit(12 * 1024 * 1024)]
    public async Task<IActionResult> Edit(int id, AssignmentFormViewModel form)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        form.AssignmentId = id;
        if (!ModelState.IsValid) return await Redisplay(actorId, form);

        var result = await WithUploadAsync(form.Attachment, file => _assignments.UpdateAsync(actorId, form.ToRequest(), file));
        if (!result.Succeeded)
        {
            if (result.Code is CourseworkResultCode.Forbidden or CourseworkResultCode.NotFound) return Failure(result);
            ModelState.AddModelError("", result.Message ?? "Không lưu được bài tập.");
            return await Redisplay(actorId, form);
        }

        Flash(result);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Roles = Roles.Teacher), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        var result = await _assignments.DeleteAsync(actorId, id);
        if (result.Code is CourseworkResultCode.NotFound or CourseworkResultCode.Forbidden) return Failure(result);
        Flash(result);
        return result.Succeeded ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id });
    }

    /// <summary>File đề bài cho giảng viên phụ trách và Admin (sinh viên tải qua SubmissionController).</summary>
    [HttpGet]
    public async Task<IActionResult> Attachment(int id)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        return FileOrBack(await _assignments.OpenAttachmentAsync(actorId, ActorRole, id), nameof(Details), new { id });
    }

    private async Task<IActionResult> Redisplay(int teacherId, AssignmentFormViewModel form)
    {
        form.Classes = await _assignments.GetTeacherClassesAsync(teacherId);
        if (form.AssignmentId is { } id)
        {
            var current = await _assignments.GetEditFormAsync(teacherId, id);
            if (current == null) return NotFound();
            form.HasSubmissions = current.HasSubmissions;
            form.CurrentAttachmentName = current.CurrentAttachmentName;
        }
        return View("Form", form);
    }
}
