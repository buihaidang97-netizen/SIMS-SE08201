using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Teacher;

/// <summary>Bảng chấm bài của giảng viên phụ trách lớp: xem bài nộp, nhập điểm/nhận xét, công bố điểm.</summary>
[Authorize(Roles = Roles.Teacher)]
public class GradingController : CourseworkControllerBase
{
    private readonly IGradingService _grading;

    public GradingController(IGradingService grading)
    {
        _grading = grading;
    }

    [HttpGet]
    public async Task<IActionResult> Index(int id, string? filter, string? search)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        var model = await _grading.GetBoardAsync(actorId, id, filter, search);
        return model == null ? NotFound() : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Submission(int id)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        var model = await _grading.GetSubmissionAsync(actorId, id);
        return model == null ? NotFound() : View(model);
    }

    // Các trang vẽ chấm gửi kèm dạng ảnh JPEG nên cho phép request lớn hơn mặc định.
    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(64 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 64 * 1024 * 1024)]
    public async Task<IActionResult> Grade(GradeFormViewModel form, List<IFormFile>? annotatedPages)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        if (form.SubmissionId <= 0) return BadRequest();
        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return RedirectToAction(nameof(Submission), new { id = form.SubmissionId });
        }

        var result = await WithUploadsAsync(annotatedPages, pages =>
            _grading.GradeAsync(actorId, form.SubmissionId, form.Score, form.Feedback, pages, form.RemoveAnnotation));
        if (result.Code is CourseworkResultCode.NotFound or CourseworkResultCode.Forbidden) return Failure(result);
        Flash(result);
        return RedirectToAction(nameof(Submission), new { id = form.SubmissionId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Publish(int id)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        var result = await _grading.PublishAsync(actorId, id);
        if (result.Code == CourseworkResultCode.NotFound) return NotFound();
        Flash(result);
        return RedirectToAction(nameof(Index), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> GradedFile(int id)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        return FileOrBack(await _grading.OpenGradedFileAsync(actorId, id), nameof(Submission), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> File(int id)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        return FileOrBack(await _grading.OpenSubmissionFileAsync(actorId, id), nameof(Submission), new { id });
    }
}
