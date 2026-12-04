using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace SIMS.Controllers;

[Authorize]
public class DashboardController : Controller
{
    public IActionResult Index() => View();
}
