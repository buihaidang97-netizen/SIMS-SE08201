using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Admin;

[Authorize(Roles = Roles.Admin)]
public class SubjectController : Controller
{
    private readonly ISubjectService _subjects;

    public SubjectController(ISubjectService subjects)
    {
        _subjects = subjects;
    }

    public async Task<IActionResult> Index() => View(await _subjects.GetAllAsync());

    [HttpGet]
    public async Task<IActionResult> Create() => View(await WithOptionsAsync(new SubjectFormViewModel()));

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(SubjectFormViewModel form)
    {
        if (!ModelState.IsValid) return View(await WithOptionsAsync(form));

        var result = await _subjects.CreateAsync(ToEntity(form));
        if (result != SubjectResult.Success)
        {
            AddError(result);
            return View(await WithOptionsAsync(form));
        }

        TempData["Success"] = $"Đã thêm môn học {form.Code.Trim().ToUpperInvariant()}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var subject = await _subjects.GetByIdAsync(id);
        if (subject == null) return NotFound();

        return View(await WithOptionsAsync(new SubjectFormViewModel
        {
            SubjectId = subject.SubjectId,
            Code = subject.Code,
            Name = subject.Name,
            Credits = subject.Credits,
            MajorId = subject.MajorId,
            PrerequisiteId = subject.PrerequisiteId,
            Description = subject.Description
        }));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(SubjectFormViewModel form)
    {
        if (!ModelState.IsValid) return View(await WithOptionsAsync(form));

        var result = await _subjects.UpdateAsync(ToEntity(form));
        if (result == SubjectResult.NotFound) return NotFound();
        if (result != SubjectResult.Success)
        {
            AddError(result);
            return View(await WithOptionsAsync(form));
        }

        TempData["Success"] = $"Đã cập nhật môn học {form.Code.Trim().ToUpperInvariant()}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _subjects.DeleteAsync(id);
        if (result == SubjectResult.Success)
            TempData["Success"] = "Đã xóa môn học.";
        else
            TempData["Error"] = result == SubjectResult.InUse
                ? "Không thể xóa: môn học đã mở lớp, có học liệu hoặc đang là môn tiên quyết của môn khác."
                : "Không tìm thấy môn học.";

        return RedirectToAction(nameof(Index));
    }

    private void AddError(SubjectResult result)
    {
        switch (result)
        {
            case SubjectResult.DuplicateCode:
                ModelState.AddModelError(nameof(SubjectFormViewModel.Code), "Mã môn học đã tồn tại");
                break;
            case SubjectResult.MajorNotFound:
                ModelState.AddModelError(nameof(SubjectFormViewModel.MajorId), "Chuyên ngành không tồn tại");
                break;
            case SubjectResult.InvalidPrerequisite:
                ModelState.AddModelError(nameof(SubjectFormViewModel.PrerequisiteId),
                    "Môn tiên quyết không hợp lệ (không tồn tại, trùng chính môn này hoặc tạo vòng tiên quyết)");
                break;
        }
    }

    private async Task<SubjectFormViewModel> WithOptionsAsync(SubjectFormViewModel form)
    {
        form.MajorOptions = await _subjects.GetMajorOptionsAsync();
        form.PrerequisiteOptions = await _subjects.GetPrerequisiteOptionsAsync(form.SubjectId);
        return form;
    }

    private static Subject ToEntity(SubjectFormViewModel form) => new()
    {
        SubjectId = form.SubjectId,
        Code = form.Code,
        Name = form.Name,
        Credits = form.Credits,
        MajorId = form.MajorId,
        PrerequisiteId = form.PrerequisiteId,
        Description = form.Description
    };
}
