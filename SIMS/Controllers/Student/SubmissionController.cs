using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Student;

/// <summary>Sinh viên xem bài tập, nộp tự luận (PDF), làm quiz và xem bảng điểm của mình.</summary>
[Authorize(Roles = Roles.Student)]
public class SubmissionController : CourseworkControllerBase
{
    private readonly ISubmissionService _submissions;
    private readonly IAssignmentService _assignments;

    public SubmissionController(ISubmissionService submissions, IAssignmentService assignments)
    {
        _submissions = submissions;
        _assignments = assignments;
    }

    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] StudentAssignmentFilter filter)
    {
        if (!TryGetActor(out var studentId)) return Forbid();
        return View(await _submissions.GetAssignmentsAsync(studentId, filter));
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        if (!TryGetActor(out var studentId)) return Forbid();
        var model = await _submissions.GetDetailAsync(studentId, id);
        return model == null ? NotFound() : View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> SubmitEssay(EssaySubmitViewModel form)
    {
        if (!TryGetActor(out var studentId)) return Forbid();
        if (form.AssignmentId <= 0) return BadRequest();
        if (!ModelState.IsValid)
        {
            TempData["Error"] = string.Join(" ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage));
            return RedirectToAction(nameof(Details), new { id = form.AssignmentId });
        }

        var result = await WithUploadAsync(form.File, file => _submissions.SubmitEssayAsync(studentId, form.AssignmentId, file, form.Note));
        if (result.Code == CourseworkResultCode.NotFound) return NotFound();
        Flash(result);
        return RedirectToAction(nameof(Details), new { id = form.AssignmentId });
    }

    [HttpGet]
    public async Task<IActionResult> Quiz(int id)
    {
        if (!TryGetActor(out var studentId)) return Forbid();
        var (result, quiz) = await _submissions.GetQuizAsync(studentId, id);
        if (result.Code == CourseworkResultCode.NotFound) return NotFound();
        if (quiz == null)
        {
            Flash(result);
            return RedirectToAction(nameof(Details), new { id });
        }
        return View(quiz);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SubmitQuiz(QuizSubmitViewModel form)
    {
        if (!TryGetActor(out var studentId)) return Forbid();
        if (form.AssignmentId <= 0) return BadRequest();

        var result = await _submissions.SubmitQuizAsync(studentId, form.AssignmentId, form.Answers);
        if (result.Code == CourseworkResultCode.NotFound) return NotFound();
        Flash(result);
        return RedirectToAction(nameof(Details), new { id = form.AssignmentId });
    }

    [HttpGet]
    public async Task<IActionResult> Grades(int? classId, string? search)
    {
        if (!TryGetActor(out var studentId)) return Forbid();
        return View(await _submissions.GetGradesAsync(studentId, classId, search));
    }

    /// <summary>File đề bài của lớp sinh viên đang học.</summary>
    [HttpGet]
    public async Task<IActionResult> Attachment(int id)
    {
        if (!TryGetActor(out var studentId)) return Forbid();
        return FileOrBack(await _assignments.OpenAttachmentAsync(studentId, Roles.Student, id), nameof(Details), new { id });
    }

    /// <summary>Bài làm có nét chấm của giảng viên (sau khi công bố điểm).</summary>
    [HttpGet]
    public async Task<IActionResult> GradedFile(int id)
    {
        if (!TryGetActor(out var studentId)) return Forbid();
        return FileOrBack(await _submissions.OpenGradedFileAsync(studentId, id), nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> File(int id)
    {
        if (!TryGetActor(out var studentId)) return Forbid();
        return FileOrBack(await _submissions.OpenOwnFileAsync(studentId, id), nameof(Details), new { id });
    }
}
