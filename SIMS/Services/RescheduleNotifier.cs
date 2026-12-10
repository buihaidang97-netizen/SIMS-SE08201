using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public class RescheduleNotifier : IRescheduleNotifier
{
    private readonly IAnnouncementService _announcements;
    private readonly ILogger<RescheduleNotifier> _logger;

    public RescheduleNotifier(IAnnouncementService announcements, ILogger<RescheduleNotifier> logger)
    {
        _announcements = announcements;
        _logger = logger;
    }

    public async Task<bool> NotifyAsync(int actorUserId, ClassSessionEditDto session, DateTime newDate, Slot slot, Room room, string reason)
    {
        var oldText = session.SlotNumber == null
            ? session.Date.ToString("dd/MM/yyyy")
            : $"{session.Date:dd/MM/yyyy} (Ca {session.SlotNumber}{(session.RoomName == null ? "" : ", phòng " + session.RoomName)})";
        var form = new AnnouncementFormViewModel
        {
            Title = $"Đổi lịch buổi {session.Number} lớp {session.ClassCode}",
            Body = $"Buổi {session.Number} của lớp {session.ClassCode} chuyển từ {oldText} sang {newDate:dd/MM/yyyy} "
                   + $"({slot.Label} {slot.StartTime:HH\\:mm}–{slot.EndTime:HH\\:mm}, phòng {room.Name}). Lý do: {reason}.",
            Audience = "Class",
            TargetId = session.ClassId
        };

        try
        {
            var result = await _announcements.SendAsync(actorUserId, admin: true, form);
            return result.Succeeded;
        }
        catch (Exception ex)
        {
            // Lịch đã đổi xong; lỗi gửi thông báo không được làm mất thay đổi đó.
            _logger.LogWarning(ex, "Không gửi được thông báo đổi lịch buổi {SessionId}", session.SessionId);
            return false;
        }
    }
}
