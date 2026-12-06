using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers;

[Authorize]
public class ProfileController : Controller
{
    private readonly IProfileService _profiles;
    private readonly IAuthCookieService _cookie;

    public ProfileController(IProfileService profiles, IAuthCookieService cookie)
    {
        _profiles = profiles;
        _cookie = cookie;
    }

    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsOnboarding => User.HasClaim("profile_incomplete", "true");

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var user = await _profiles.GetByIdAsync(CurrentUserId);
        if (user == null) return NotFound();

        ViewBag.MustCompleteProfile = IsOnboarding;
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
        var user = await _profiles.GetByIdAsync(CurrentUserId);
        if (user == null) return NotFound();

        var mustComplete = IsOnboarding;
        ViewBag.MustCompleteProfile = mustComplete;

        if (mustComplete)
        {
            if (string.IsNullOrWhiteSpace(form.Phone))
                ModelState.AddModelError(nameof(form.Phone), "Nhập số điện thoại");
            if (!form.DateOfBirth.HasValue)
                ModelState.AddModelError(nameof(form.DateOfBirth), "Chọn ngày sinh");
            if (!form.Gender.HasValue)
                ModelState.AddModelError(nameof(form.Gender), "Chọn giới tính");
            if (user.Role == Roles.Student && string.IsNullOrWhiteSpace(form.StudentCode))
                ModelState.AddModelError(nameof(form.StudentCode), "Nhập mã sinh viên");
            if (string.IsNullOrWhiteSpace(form.Address))
                ModelState.AddModelError(nameof(form.Address), "Nhập địa chỉ");
        }

        if (!ModelState.IsValid)
        {
            form.Email = user.Email;
            form.Role = user.Role;
            form.CreatedAt = user.CreatedAt;
            return View(form);
        }

        user.FullName = form.FullName.Trim();
        user.Phone = string.IsNullOrWhiteSpace(form.Phone) ? null : form.Phone.Trim();
        user.Address = string.IsNullOrWhiteSpace(form.Address) ? null : form.Address.Trim();
        user.DateOfBirth = form.DateOfBirth;
        user.Gender = form.Gender;
        if (user.Role == Roles.Student)
            user.StudentCode = string.IsNullOrWhiteSpace(form.StudentCode) ? null : form.StudentCode.Trim().ToUpperInvariant();

        try
        {
            await _profiles.UpdateAsync(user, null);
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError(nameof(form.StudentCode), ex.Message);
            form.Email = user.Email;
            form.Role = user.Role;
            form.CreatedAt = user.CreatedAt;
            return View(form);
        }

        if (mustComplete && _profiles.IsProfileComplete(user))
        {
            if (user.Status != UserStatuses.Active)
            {
                await _cookie.SignInAsync(user, profileIncomplete: false, accountStatus: user.Status);
                return RedirectToAction("AccountStatus", "Login");
            }

            await _cookie.SignInAsync(user, profileIncomplete: false);
            return RedirectToAction("Index", "Dashboard");
        }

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

        if (!await _profiles.ChangePasswordAsync(CurrentUserId, form.CurrentPassword, form.NewPassword))
        {
            ModelState.AddModelError(nameof(form.CurrentPassword), "Mật khẩu hiện tại không đúng.");
            return View(form);
        }

        TempData["Ok"] = "Đã đổi mật khẩu.";
        return RedirectToAction(nameof(Index));
    }
}
