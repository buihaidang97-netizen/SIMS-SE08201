using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.SimsDB.Entities;
namespace SIMS.Controllers.Admin;

[Authorize(Roles = Roles.Admin), Route("Admin/Notifications")]
public sealed class AdminAnnouncementsController(IAnnouncementService service) : AnnouncementsControllerBase(service)
{
    protected override bool IsAdmin => true;
}
