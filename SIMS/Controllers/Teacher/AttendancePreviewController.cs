using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Models;
using SIMS.Preview;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Teacher;

[Authorize(Roles = Roles.Teacher)]
public class AttendancePreviewController : Controller
{
    private readonly IWebHostEnvironment _environment;

    public AttendancePreviewController(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    [HttpGet]
    public IActionResult Index(int? classRoomId, int? classSessionId)
    {
        if (!_environment.IsDevelopment()) return NotFound();
        if (!ModelState.IsValid) return BadRequest();

        var model = AttendancePreviewData.Create(classRoomId, classSessionId);
        return model == null ? BadRequest("Lớp hoặc buổi học mẫu không hợp lệ.") : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Check(AttendanceFormViewModel form)
    {
        if (!_environment.IsDevelopment()) return NotFound();

        var model = AttendancePreviewData.Create(form.ClassRoomId, form.ClassSessionId);
        if (model == null) return BadRequest("Lớp hoặc buổi học mẫu không hợp lệ.");

        var rosterError = AttendancePreviewData.ApplySubmission(model, form);
        if (rosterError != null)
        {
            // Không cho attempted values của danh sách giả mạo lấn dữ liệu hiển thị.
            ModelState.Clear();
            ModelState.AddModelError("", rosterError.ErrorMessage!);
        }

        ViewData["PreviewValidated"] = ModelState.IsValid;
        return View("Index", model);
    }
}
