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

    public async Task<IActionResult> Index(string? q, string? role, string? status, int? majorId)
    {
        var vm = new UserListViewModel
        {
            Users = await _users.SearchAsync(q, role, status, majorId),
            Majors = await _majors.GetAllAsync(),
            Query = q,
            Role = role,
            Status = status,
            MajorId = majorId
        };
        return View(vm);
    }

    [HttpGet]
    public IActionResult Create() => View(new UserFormViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserFormViewModel form)
    {
        if (string.IsNullOrWhiteSpace(form.Password))
            ModelState.AddModelError(nameof(form.Password), "Nhập mật khẩu");
        if (!ModelState.IsValid) return View(form);

        var user = new User
        {
            FullName = form.FullName,
            Email = form.Email,
            Role = form.Role,
            StudentCode = form.StudentCode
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
            StudentCode = user.StudentCode
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(UserFormViewModel form)
    {
        if (!ModelState.IsValid) return View(form);

        var user = await _users.GetByIdAsync(form.UserId);
        if (user == null) return NotFound();

        user.FullName = form.FullName;
        user.Email = form.Email;
        user.Role = form.Role;
        user.StudentCode = form.StudentCode;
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
            return View(form);
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int id, string status)
    {
        if (id == int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!) && status != UserStatuses.Active)
        {
            TempData["Error"] = "Không thể khóa hoặc từ chối tài khoản đang đăng nhập.";
            return RedirectToAction(nameof(Index));
        }

        if (await _users.SetStatusAsync(id, status))
        {
            TempData["Ok"] = status switch
            {
                UserStatuses.Active => "Đã kích hoạt tài khoản.",
                UserStatuses.Rejected => "Đã từ chối xác nhận tài khoản.",
                _ => "Đã chuyển tài khoản sang trạng thái chờ xác nhận."
            };
        }
        return RedirectToAction(nameof(Index));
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
    public async Task<IActionResult> Delete(int id)
    {
        if (id == int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!))
        {
            TempData["Error"] = "Không thể xóa tài khoản đang đăng nhập.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            await _users.DeleteAsync(id);
            TempData["Ok"] = "Đã xóa tài khoản.";
        }
        catch (InvalidOperationException ex)
        {
            TempData["Error"] = ex.Message;
        }
        return RedirectToAction(nameof(Index));
    }
}
