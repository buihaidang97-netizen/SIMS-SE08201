using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Admin;

[Authorize(Roles = Roles.Admin)]
public class UsersController : Controller
{
    private readonly IUserService _users;
    private readonly IMajorService _majors;

    public UsersController(IUserService users, IMajorService majors)
    {
        _users = users;
        _majors = majors;
    }

    // Chỉ hiển thị tài khoản ĐÃ TRONG HỆ THỐNG (Active / Inactive — cơ chế Khóa / Mở khóa).
    public async Task<IActionResult> Index(string? q, string? role, string? status, int? majorId)
    {
        var safeStatus = status is UserStatuses.Active or UserStatuses.Inactive ? status : null;
        var vm = new UserListViewModel
        {
            Users = await _users.SearchAsync(q, role, safeStatus, majorId, UserStatuses.InSystem),
            Majors = await _majors.GetAllAsync(),
            Query = q,
            Role = role,
            Status = safeStatus,
            MajorId = majorId,
            PendingCount = await _users.CountByStatusAsync(UserStatuses.Pending)
        };
        return View(vm);
    }

    // Danh sách đăng ký CHƯA VÀO HỆ THỐNG (Pending / Rejected — cơ chế Phê duyệt / Từ chối / Xóa đơn).
    public async Task<IActionResult> Pending(string? q, string? status, int? majorId)
    {
        var safeStatus = status is UserStatuses.Pending or UserStatuses.Rejected ? status : null;
        var vm = new UserListViewModel
        {
            Users = await _users.SearchAsync(q, null, safeStatus, majorId, UserStatuses.RegistrationQueue),
            Majors = await _majors.GetAllAsync(),
            Query = q,
            Status = safeStatus,
            MajorId = majorId,
            PendingCount = await _users.CountByStatusAsync(UserStatuses.Pending)
        };
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Create() => View(new UserFormViewModel
    {
        Majors = await _majors.GetAllAsync()
    });

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserFormViewModel form)
    {
        if (string.IsNullOrWhiteSpace(form.Password))
            ModelState.AddModelError(nameof(form.Password), "Nhập mật khẩu");
        if (!ModelState.IsValid)
        {
            form.Majors = await _majors.GetAllAsync();
            return View(form);
        }

        var user = new User
        {
            FullName = form.FullName,
            Email = form.Email,
            Role = form.Role,
            StudentCode = form.StudentCode,
            MajorId = form.Role == Roles.Student ? form.MajorId : null,
            Phone = string.IsNullOrWhiteSpace(form.Phone) ? null : form.Phone.Trim()
        };

        try
        {
            await _users.CreateAsync(user, form.Password!);
        }
        catch (InvalidOperationException ex)
        {
            var field = ex.Message.Contains("Mã sinh viên", StringComparison.OrdinalIgnoreCase)
                ? nameof(form.StudentCode)
                : nameof(form.Email);
            ModelState.AddModelError(field, ex.Message);
            form.Majors = await _majors.GetAllAsync();
            return View(form);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var user = await _users.GetByIdAsync(id);
        if (user == null) return NotFound();

        return View(new UserFormViewModel
        {
            UserId = user.UserId,
            FullName = user.FullName,
            Email = user.Email,
            Role = user.Role,
            StudentCode = user.StudentCode,
            MajorId = user.MajorId,
            Phone = user.Phone,
            Majors = await _majors.GetAllAsync()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UserFormViewModel form)
    {
        if (!ModelState.IsValid)
        {
            form.Majors = await _majors.GetAllAsync();
            return View(form);
        }

        var user = await _users.GetByIdAsync(form.UserId);
        if (user == null) return NotFound();

        user.FullName = form.FullName;
        user.Email = form.Email;
        user.Role = form.Role;
        user.StudentCode = form.StudentCode;
        user.MajorId = form.Role == Roles.Student ? form.MajorId : null;
        user.Phone = string.IsNullOrWhiteSpace(form.Phone) ? null : form.Phone.Trim();
        try
        {
            await _users.UpdateAsync(user, form.Password);
        }
        catch (InvalidOperationException ex)
        {
            var field = ex.Message.Contains("Mã sinh viên", StringComparison.OrdinalIgnoreCase)
                ? nameof(form.StudentCode)
                : nameof(form.Email);
            ModelState.AddModelError(field, ex.Message);
            form.Majors = await _majors.GetAllAsync();
            return View(form);
        }

        TempData["Ok"] = "Đã cập nhật thông tin người dùng.";
        return user.Status is UserStatuses.Pending or UserStatuses.Rejected
            ? RedirectToAction(nameof(Pending))
            : RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int id, string status, string? returnTo = null)
    {
        var targetAction = string.Equals(returnTo, nameof(Pending), StringComparison.OrdinalIgnoreCase)
            ? nameof(Pending)
            : nameof(Index);

        if (id == int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!) && status != UserStatuses.Active)
        {
            TempData["Error"] = "Không thể khóa hoặc từ chối tài khoản đang đăng nhập.";
            return RedirectToAction(targetAction);
        }

        if (await _users.SetStatusAsync(id, status))
        {
            TempData["Ok"] = status switch
            {
                UserStatuses.Active when targetAction == nameof(Pending) => "Đã phê duyệt tài khoản và chuyển vào hệ thống.",
                UserStatuses.Active => "Đã mở khóa tài khoản.",
                UserStatuses.Inactive => "Đã khóa tài khoản.",
                UserStatuses.Rejected => "Đã từ chối đơn đăng ký (tài khoản sẽ tự động xóa sau 7 ngày).",
                _ => "Đã cập nhật trạng thái tài khoản."
            };
        }
        return RedirectToAction(targetAction);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id)
    {
        if (id == int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!))
        {
            TempData["Error"] = "Không thể khóa tài khoản đang đăng nhập.";
            return RedirectToAction(nameof(Index));
        }

        if (await _users.ToggleStatusAsync(id))
            TempData["Ok"] = "Đã cập nhật trạng thái tài khoản.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, string? returnTo = null)
    {
        var targetAction = string.Equals(returnTo, nameof(Pending), StringComparison.OrdinalIgnoreCase)
            ? nameof(Pending)
            : nameof(Index);

        if (id == int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!))
        {
            TempData["Error"] = "Không thể xóa tài khoản đang đăng nhập.";
            return RedirectToAction(targetAction);
        }

        try
        {
            await _users.DeleteAsync(id);
            TempData["Ok"] = targetAction == nameof(Pending)
                ? "Đã xóa đơn đăng ký. Sinh viên có thể đăng ký lại bằng email/MSSV này."
                : "Đã xóa tài khoản.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(targetAction);
    }
}
