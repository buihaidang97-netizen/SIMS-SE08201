using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Controllers;

[Authorize]
public class ProfileController : Controller
{
    private readonly IUserService _users;

    public ProfileController(IUserService users)
    {
        _users = users;
    }

    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var user = await _users.GetByIdAsync(CurrentUserId);
        if (user == null) return NotFound();

        return View(new ProfileViewModel
        {
            FullName = user.FullName,
            Phone = user.Phone,
            Address = user.Address,
            DateOfBirth = user.DateOfBirth,
            Gender = user.Gender,
            Email = user.Email,
            Role = user.Role,
            StudentCode = user.StudentCode,
            CreatedAt = user.CreatedAt
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ProfileViewModel form)
    {
        var user = await _users.GetByIdAsync(CurrentUserId);
        if (user == null) return NotFound();

        if (!ModelState.IsValid)
        {
            form.Email = user.Email;
            form.Role = user.Role;
            form.StudentCode = user.StudentCode;
            form.CreatedAt = user.CreatedAt;
            return View(form);
        }

        user.FullName = form.FullName;
        user.Phone = form.Phone;
        user.Address = form.Address;
        user.DateOfBirth = form.DateOfBirth;
        user.Gender = form.Gender;
        await _users.UpdateAsync(user, null);

        TempData["Ok"] = "Đã lưu thông tin cá nhân.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordViewModel form)
    {
        if (!ModelState.IsValid) return View(form);

        if (!await _users.ChangePasswordAsync(CurrentUserId, form.CurrentPassword, form.NewPassword))
        {
            ModelState.AddModelError(nameof(form.CurrentPassword), "Mật khẩu hiện tại không đúng.");
            return View(form);
        }

        TempData["Ok"] = "Đã đổi mật khẩu.";
        return RedirectToAction(nameof(Index));
    }
}
