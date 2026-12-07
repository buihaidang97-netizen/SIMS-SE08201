using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers;

[Authorize]
public class DashboardController : Controller
{
    private readonly IDashboardService _dashboard;

    public DashboardController(IDashboardService dashboard)
    {
        _dashboard = dashboard;
    }

    public async Task<IActionResult> Index()
    {
        var idText = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var userId = int.TryParse(idText, out var parsed) ? parsed : 0;
        var role = User.FindFirstValue(ClaimTypes.Role) ?? Roles.Student;
        var name = User.Identity?.Name ?? "";

        var vm = await _dashboard.GetDashboardAsync(userId, role, name);
        return View(vm);
    }
}
