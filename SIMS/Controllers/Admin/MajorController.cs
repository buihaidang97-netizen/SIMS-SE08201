using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Admin;

[Authorize(Roles = Roles.Admin)]
public class MajorController : Controller
{
    private readonly IMajorService _majors;

    public MajorController(IMajorService majors)
    {
        _majors = majors;
    }

    public async Task<IActionResult> Index(string? q, MajorSort sort = MajorSort.Code, MajorQuickFilter filter = MajorQuickFilter.All) =>
        View(await _majors.GetListAsync(q, sort, filter));

    [HttpGet]
    public IActionResult Create() => View(new MajorFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(MajorFormViewModel form)
    {
        if (!ModelState.IsValid) return View(form);

        var result = await _majors.CreateAsync(ToEntity(form));
        if (result == MajorResult.DuplicateCode)
        {
            ModelState.AddModelError(nameof(form.Code), "Mã chuyên ngành đã tồn tại");
            return View(form);
        }

        TempData["Success"] = $"Đã thêm chuyên ngành {form.Name.Trim()}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var major = await _majors.GetByIdAsync(id);
        if (major == null) return NotFound();

        return View(new MajorFormViewModel
        {
            MajorId = major.MajorId,
            Code = major.Code,
            Name = major.Name,
            Description = major.Description
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(MajorFormViewModel form)
    {
        if (!ModelState.IsValid) return View(form);

        var result = await _majors.UpdateAsync(ToEntity(form));
        switch (result)
        {
            case MajorResult.NotFound:
                return NotFound();
            case MajorResult.DuplicateCode:
                ModelState.AddModelError(nameof(form.Code), "Mã chuyên ngành đã tồn tại");
                return View(form);
        }

        TempData["Success"] = $"Đã cập nhật chuyên ngành {form.Name.Trim()}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var result = await _majors.DeleteAsync(id);
        if (result == MajorResult.Success)
            TempData["Success"] = "Đã xóa chuyên ngành.";
        else
            TempData["Error"] = result == MajorResult.InUse
                ? "Không thể xóa: chuyên ngành đang có môn học, sinh viên, lớp hoặc thông báo liên quan."
                : "Không tìm thấy chuyên ngành.";

        return RedirectToAction(nameof(Index));
    }

    private static Major ToEntity(MajorFormViewModel form) => new()
    {
        MajorId = form.MajorId,
        Code = form.Code,
        Name = form.Name,
        Description = form.Description
    };
}
