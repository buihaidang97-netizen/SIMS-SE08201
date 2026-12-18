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
    private readonly IMajorService _majors;
    private readonly IAuthCookieService _cookie;

    public ProfileController(IProfileService profiles, IMajorService majors, IAuthCookieService cookie)
    {
        _profiles = profiles;
        _majors = majors;
        _cookie = cookie;
    }

    private int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
    private bool IsOnboarding => User.HasClaim("profile_incomplete", "true");

    /// <summary>Hiển thị hồ sơ cá nhân hiện tại (khóa Họ tên, MSSV, Chuyên ngành nếu sinh viên đã hoàn tất đăng ký).</summary>
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var user = await _profiles.GetByIdAsync(CurrentUserId);
        if (user == null) return NotFound();

        var majors = await _majors.GetAllAsync();
        var mustComplete = IsOnboarding;
        ViewBag.MustCompleteProfile = mustComplete;
        ViewBag.IsLockedStudent = user.Role == Roles.Student && !mustComplete;

        return View(new ProfileViewModel
        {
            FullName = user.FullName,
            Email = user.Email,
            Phone = user.Phone,
            Address = user.Address,
            DateOfBirth = user.DateOfBirth,
            Gender = user.Gender,
            Role = user.Role,
            StudentCode = user.StudentCode,
            MajorId = user.MajorId,
            MajorName = majors.FirstOrDefault(m => m.MajorId == user.MajorId)?.Name,
            Majors = majors,
            CreatedAt = user.CreatedAt
        });
    }

    /// <summary>Lưu cập nhật hồ sơ: chặn ghi đè 3 trường định danh của sinh viên phía server, gỡ cờ profile_incomplete khi hoàn tất.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ProfileViewModel form)
    {
        var user = await _profiles.GetByIdAsync(CurrentUserId);
        if (user == null) return NotFound();

        var majors = await _majors.GetAllAsync();
        var mustComplete = IsOnboarding;
        var isLockedStudent = user.Role == Roles.Student && !mustComplete;
        ViewBag.MustCompleteProfile = mustComplete;
        ViewBag.IsLockedStudent = isLockedStudent;

        if (!isLockedStudent && string.IsNullOrWhiteSpace(form.FullName))
            ModelState.AddModelError(nameof(form.FullName), "Nhập họ tên");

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
            if (user.Role == Roles.Student && !form.MajorId.HasValue)
                ModelState.AddModelError(nameof(form.MajorId), "Chọn chuyên ngành");
            if (string.IsNullOrWhiteSpace(form.Address))
                ModelState.AddModelError(nameof(form.Address), "Nhập địa chỉ");
        }

        if (!ModelState.IsValid)
        {
            PopulateDisplayFields(form, user, majors, isLockedStudent);
            return View(form);
        }

        var emailChanged = !string.Equals(user.Email, form.Email.Trim(), StringComparison.OrdinalIgnoreCase);

        if (isLockedStudent)
        {
            // Sinh viên sau khi đăng ký chỉ được đổi email, số điện thoại và thông tin cá nhân phụ;
            // Họ tên, mã sinh viên và chuyên ngành cố định — chỉ Admin mới có quyền sửa.
            user.Email = form.Email.Trim();
            user.Phone = string.IsNullOrWhiteSpace(form.Phone) ? null : form.Phone.Trim();
            user.Address = string.IsNullOrWhiteSpace(form.Address) ? null : form.Address.Trim();
            user.DateOfBirth = form.DateOfBirth;
            user.Gender = form.Gender;
        }
        else
        {
            user.FullName = form.FullName!.Trim();
            user.Email = form.Email.Trim();
            user.Phone = string.IsNullOrWhiteSpace(form.Phone) ? null : form.Phone.Trim();
            user.Address = string.IsNullOrWhiteSpace(form.Address) ? null : form.Address.Trim();
            user.DateOfBirth = form.DateOfBirth;
            user.Gender = form.Gender;
            if (user.Role == Roles.Student)
            {
                user.StudentCode = string.IsNullOrWhiteSpace(form.StudentCode) ? null : form.StudentCode.Trim().ToUpperInvariant();
                user.MajorId = form.MajorId;
            }
        }

        try
        {
            await _profiles.UpdateAsync(user, null);
        }
        catch (InvalidOperationException ex)
        {
            var field = ex.Message.Contains("Email", StringComparison.OrdinalIgnoreCase)
                ? nameof(form.Email)
                : nameof(form.StudentCode);
            ModelState.AddModelError(field, ex.Message);
            PopulateDisplayFields(form, user, majors, isLockedStudent);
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

        if (emailChanged)
            await _cookie.SignInAsync(user, profileIncomplete: mustComplete, accountStatus: user.Status);

        TempData["Ok"] = "Đã lưu thông tin cá nhân.";
        return RedirectToAction(nameof(Index));
    }

    private static void PopulateDisplayFields(
        ProfileViewModel form,
        User user,
        List<MajorListItemDto> majors,
        bool isLockedStudent)
    {
        form.Role = user.Role;
        form.CreatedAt = user.CreatedAt;
        form.Majors = majors;
        form.MajorName = majors.FirstOrDefault(m => m.MajorId == user.MajorId)?.Name;
        if (isLockedStudent)
        {
            form.FullName = user.FullName;
            form.StudentCode = user.StudentCode;
            form.MajorId = user.MajorId;
        }
    }

    /// <summary>Mở trang đổi mật khẩu cá nhân.</summary>
    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordViewModel());

    /// <summary>Xử lý đổi mật khẩu: bắt buộc nhập đúng mật khẩu hiện tại (BCrypt) trước khi cập nhật mật khẩu mới.</summary>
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
