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

    public UsersController(IUserService users)
    {
        _users = users;
    }

    public async Task<IActionResult> Index() => View(await _users.GetAllAsync());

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
            ModelState.AddModelError(nameof(form.Email), ex.Message);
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
        await _users.UpdateAsync(user, form.Password);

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

        await _users.DeleteAsync(id);
        return RedirectToAction(nameof(Index));
    }
}
