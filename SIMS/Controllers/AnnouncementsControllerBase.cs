using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
namespace SIMS.Controllers;

[Authorize]
public abstract class AnnouncementsControllerBase(IAnnouncementService service) : Controller
{
    protected abstract bool IsAdmin { get; }
    private int Actor() => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;
    [HttpGet("")]
    public async Task<IActionResult> Index(int page = 1, CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid || page < 1 || page > 100000) return BadRequest();
        var result = await service.GetAsync(Actor(), IsAdmin, page, cancellationToken);
        return result.Succeeded ? View("~/Views/Announcements/Index.cshtml", result.Data) : Failure(result.Code);
    }
    [HttpPost("Send"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(AnnouncementFormViewModel form, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var result = await service.SendAsync(Actor(), IsAdmin, form, cancellationToken);
            if (result.Succeeded)
            {
                TempData["AnnouncementMessage"] = result.Data > 0 ? $"Đã gửi thông báo đến {result.Data} sinh viên." : "Thông báo này đã được gửi trước đó.";
                return RedirectToAction(nameof(Index));
            }
            if (result.Code == NotificationResultCode.Forbidden) return Forbid();
            if (result.Code == NotificationResultCode.Unavailable) return Failure(result.Code);
            ModelState.AddModelError("", "Kiểm tra phạm vi gửi và người nhận; lớp/chuyên ngành phải tồn tại và có sinh viên đủ điều kiện. Mã gửi cũ chỉ dùng lại cùng nội dung.");
        }
        var data = await service.GetAsync(Actor(), IsAdmin, 1, cancellationToken);
        if (!data.Succeeded) return Failure(data.Code);
        data.Data!.Form = form;
        Response.StatusCode = 400;
        return View("~/Views/Announcements/Index.cshtml", data.Data);
    }
    [HttpPost("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        if (!IsAdmin) return Forbid();
        if (!ModelState.IsValid || id == Guid.Empty) return BadRequest();
        var result = await service.DeleteAsync(Actor(), id, cancellationToken);
        if (!result.Succeeded) return Failure(result.Code);
        TempData["AnnouncementMessage"] = "Đã xóa thông báo khỏi danh sách và hộp thư người nhận.";
        return RedirectToAction(nameof(Index));
    }
    private IActionResult Failure(NotificationResultCode code) => code switch
    {
        NotificationResultCode.Forbidden => Forbid(),
        NotificationResultCode.NotFound => NotFound(),
        _ => Problem(statusCode: 503, title: "Không thể xử lý thông báo. Nội dung chưa gửi có thể thử lại.")
    };
}
