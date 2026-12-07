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
    public async Task<IActionResult> Index(int page = 1, string? search = null, string? audience = null, CancellationToken cancellationToken = default)
    {
        if (!ModelState.IsValid || !ValidFilters(page, search, audience)) return BadRequest();
        var result = await service.GetAsync(Actor(), IsAdmin, page, search, audience, cancellationToken);
        return result.Succeeded ? View("~/Views/Announcements/Index.cshtml", result.Data) : Failure(result.Code);
    }
    [HttpPost("Send"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Send(AnnouncementFormViewModel form, string? search, string? audience, int page = 1, CancellationToken cancellationToken = default)
    {
        if (!ValidFilters(page, search, audience)) return BadRequest();
        if (ModelState.IsValid)
        {
            var result = await service.SendAsync(Actor(), IsAdmin, form, cancellationToken);
            if (result.Succeeded)
            {
                TempData["AnnouncementMessage"] = result.Data > 0 ? $"Đã gửi thông báo đến {result.Data} sinh viên." : "Thông báo này đã được gửi trước đó.";
                return RedirectToAction(nameof(Index), new { search, audience, page });
            }
            if (result.Code == NotificationResultCode.Forbidden) return Forbid();
            if (result.Code == NotificationResultCode.Unavailable) return Failure(result.Code);
            ModelState.AddModelError("", "Kiểm tra phạm vi gửi và người nhận; lớp/chuyên ngành phải tồn tại và có sinh viên đủ điều kiện. Mã gửi cũ chỉ dùng lại cùng nội dung.");
        }
        var data = await service.GetAsync(Actor(), IsAdmin, page, search, audience, cancellationToken);
        if (!data.Succeeded) return Failure(data.Code);
        data.Data!.Form = form;
        Response.StatusCode = 400;
        return View("~/Views/Announcements/Index.cshtml", data.Data);
    }
    [HttpPost("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(Guid id, string? search, string? audience, int page = 1, CancellationToken cancellationToken = default)
    {
        if (!IsAdmin) return Forbid();
        if (!ModelState.IsValid || id == Guid.Empty || !ValidFilters(page, search, audience)) return BadRequest();
        var result = await service.DeleteAsync(Actor(), id, cancellationToken);
        if (!result.Succeeded) return Failure(result.Code);
        TempData["AnnouncementMessage"] = "Đã xóa thông báo khỏi danh sách và hộp thư người nhận.";
        return RedirectToAction(nameof(Index), new { search, audience, page });
    }
    private bool ValidFilters(int page, string? search, string? audience)
        => page is >= 1 and <= 100000 && (search?.Trim().Length ?? 0) <= 100
            && audience is null or "" or "School" or "Major" or "Class"
            && (IsAdmin || audience is null or "" or "Class");
    private IActionResult Failure(NotificationResultCode code) => code switch
    {
        NotificationResultCode.Forbidden => Forbid(),
        NotificationResultCode.NotFound => NotFound(),
        _ => Problem(statusCode: 503, title: "Không thể xử lý thông báo. Nội dung chưa gửi có thể thử lại.")
    };
}
