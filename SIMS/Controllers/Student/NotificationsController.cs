using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers.Student;

[Authorize(Roles = Roles.Student)]
public sealed class NotificationsController : Controller
{
    private readonly IStudentNotificationService _notifications;

    public NotificationsController(IStudentNotificationService notifications) => _notifications = notifications;

    [HttpGet]
    public async Task<IActionResult> Index(bool unreadOnly = false, int page = 1, CancellationToken cancellationToken = default)
    {
        if (!TryGetActor(out var actor)) return Forbid();
        if (!ModelState.IsValid || page <= 0) return BadRequest();
        var result = await _notifications.GetInboxAsync(actor, unreadOnly, page, cancellationToken);
        return result.Succeeded ? View(new NotificationsViewModel { Inbox = result.Data! }) : Failure(result.Code);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(long notificationId, bool unreadOnly = false, int page = 1, CancellationToken cancellationToken = default)
    {
        if (!TryGetActor(out var actor)) return Forbid();
        if (!ModelState.IsValid || notificationId <= 0 || page <= 0) return BadRequest();
        var result = await _notifications.MarkReadAsync(actor, notificationId, cancellationToken);
        if (!result.Succeeded) return Failure(result.Code);
        TempData["NotificationMessage"] = "Đã đánh dấu thông báo là đã đọc.";
        return RedirectToAction(nameof(Index), new { unreadOnly, page });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(bool unreadOnly = false, int page = 1, CancellationToken cancellationToken = default)
    {
        if (!TryGetActor(out var actor)) return Forbid();
        if (!ModelState.IsValid || page <= 0) return BadRequest();
        var result = await _notifications.MarkAllReadAsync(actor, cancellationToken);
        if (!result.Succeeded) return Failure(result.Code);
        TempData["NotificationMessage"] = result.Data > 0 ? $"Đã đánh dấu {result.Data} thông báo là đã đọc." : "Không có thông báo chưa đọc.";
        return RedirectToAction(nameof(Index), new { unreadOnly, page });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAnnouncementRead(Guid announcementId, bool unreadOnly = false, int page = 1, CancellationToken cancellationToken = default)
    {
        if (!TryGetActor(out var actor)) return Forbid();
        if (!ModelState.IsValid || announcementId == Guid.Empty || page <= 0) return BadRequest();
        var result = await _notifications.MarkAnnouncementReadAsync(actor, announcementId, cancellationToken);
        if (!result.Succeeded) return Failure(result.Code);
        TempData["NotificationMessage"] = "Đã đánh dấu thông báo là đã đọc.";
        return RedirectToAction(nameof(Index), new { unreadOnly, page });
    }

    private bool TryGetActor(out int actor)
        => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None, CultureInfo.InvariantCulture, out actor) && actor > 0;

    private IActionResult Failure(NotificationResultCode code) => code switch
    {
        NotificationResultCode.Forbidden => Forbid(),
        NotificationResultCode.NotFound => NotFound(),
        _ => Problem(statusCode: 503, title: "Không thể tải hoặc cập nhật thông báo. Vui lòng thử lại.")
    };
}
