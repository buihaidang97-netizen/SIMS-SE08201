using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.SimsDB.Entities;
namespace SIMS.Controllers.Teacher;

[Authorize(Roles = Roles.Teacher), Route("Teacher/Notifications")]
public sealed class TeacherAnnouncementsController(IAnnouncementService service) : AnnouncementsControllerBase(service)
{
    protected override bool IsAdmin => false;
}
