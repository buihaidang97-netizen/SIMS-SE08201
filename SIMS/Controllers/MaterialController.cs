using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers;

// ============================================================================
// [CONTROLLER HỌC LIỆU]  URL gốc: /Material
// Tính năng:
//   1. Index    (GET  /Material)             -> GV: trang quản lý học liệu (Views/Material/Teacher.cshtml)
//                                              SV: trang xem học liệu theo môn (Views/Material/Student.cshtml)
//   2. Upload   (POST /Material/Upload)      -> GV đăng học liệu (<= 20MB)
//   3. Delete   (POST /Material/Delete/5)    -> GV xóa học liệu của mình
//   4. Download (GET  /Material/Download/5)  -> Tải học liệu (có kiểm tra quyền)
// Nghiệp vụ: SIMS/Services/MaterialService.cs
// ============================================================================

/// <summary>Học liệu: giảng viên đăng/xóa của mình, sinh viên xem và tải học liệu môn đang học.</summary>
// [Authorize] không chỉ định role: ai đăng nhập cũng vào được, rồi phân nhánh theo vai trò trong action.
[Authorize]
public class MaterialController : CourseworkControllerBase
{
    private readonly IMaterialService _materials;

    public MaterialController(IMaterialService materials)
    {
        _materials = materials;
    }

    // ---------------- [1] TRANG HỌC LIỆU (theo vai trò) ----------------
    [HttpGet]
    public async Task<IActionResult> Index(string? search, int? subjectId)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        // GV -> view "Teacher"; SV -> view "Student"; Admin -> 403 (Admin xem thống kê ở /Report).
        if (User.IsInRole(Roles.Teacher))
            return View("Teacher", await _materials.GetTeacherPageAsync(actorId, search, subjectId));
        if (User.IsInRole(Roles.Student))
            return View("Student", await _materials.GetStudentPageAsync(actorId, search, subjectId));
        return Forbid();
    }

    // ---------------- [2] ĐĂNG HỌC LIỆU ----------------
    // [Bind(Prefix = "Upload")]: các ô input trên form có tên dạng "Upload.Title", "Upload.File"...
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

        // Service kiểm tra lớp thuộc GV, tiêu đề, file rồi lưu.
        var result = await WithUploadAsync(form.File, file => _materials.UploadAsync(actorId, form.ClassId, form.Title, form.Description, file));
        Flash(result);
        return RedirectToAction(nameof(Index));
    }

    // ---------------- [3] XÓA HỌC LIỆU ----------------
    [HttpPost, Authorize(Roles = Roles.Teacher), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        var result = await _materials.DeleteAsync(actorId, id);
        // Xóa học liệu của GV khác -> 403.
        if (result.Code == CourseworkResultCode.Forbidden) return Forbid();
        Flash(result);
        return RedirectToAction(nameof(Index));
    }

    // ---------------- [4] TẢI HỌC LIỆU ----------------
    [HttpGet]
    public async Task<IActionResult> Download(int id)
    {
        if (!TryGetActor(out var actorId)) return Forbid();
        // Service kiểm tra quyền theo vai trò (Admin / GV dạy môn / SV học môn).
        return FileOrBack(await _materials.OpenAsync(actorId, ActorRole, id), nameof(Index));
    }
}
