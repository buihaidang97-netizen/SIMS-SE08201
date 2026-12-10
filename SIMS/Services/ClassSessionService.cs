using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public class ClassSessionService : IClassSessionService
{
    private readonly IClassRepository _repo;
    private readonly IAnnouncementService _announcements;
    private readonly TimeProvider _clock;
    private readonly ILogger<ClassSessionService> _logger;

    public ClassSessionService(IClassRepository repo, IAnnouncementService announcements, TimeProvider clock, ILogger<ClassSessionService> logger)
    {
        _repo = repo;
        _announcements = announcements;
        _clock = clock;
        _logger = logger;
    }

    private DateTime Today => _clock.GetLocalNow().Date;

    /// <summary>Buổi cần đổi lịch; trạng thái lớp tự tính theo ngày (lớp đã qua buổi cuối là Đã đóng).</summary>
    public async Task<ClassSessionEditDto?> GetSessionAsync(int sessionId)
    {
        var session = await _repo.GetSessionEditAsync(sessionId);
        if (session == null)
            return null;
        var classRoom = await _repo.GetByIdAsync(session.ClassId);
        return classRoom == null ? session
            : session with { ClassStatus = ClassStatusRules.Compute(classRoom.StartDate, classRoom.EndDate, Today, classRoom.Status) };
    }

    /// <summary>
    /// Đổi lịch 1 buổi: không đổi buổi đã điểm danh hoặc lớp đã đóng; ca/phòng/lý do bắt buộc;
    /// không trùng phòng/GV (trừ chính buổi đó). Sau khi đổi gửi thông báo tới SV của lớp –
    /// gửi lỗi thì lịch vẫn giữ thay đổi.
    /// </summary>
    public async Task<ClassOperationResult> RescheduleAsync(int actorUserId, RescheduleRequest request)
    {
        var session = await GetSessionAsync(request.SessionId);
        if (session == null)
            return ClassOperationResult.Fail(ClassResult.NotFound);

        if (session.HasAttendance || session.ClassStatus == ClassStatusRules.Closed)
            return new ClassOperationResult(ClassResult.SessionLocked, session.ClassId);

        var reason = (request.Reason ?? "").Trim();
        var slot = await _repo.GetSlotAsync(request.SlotNumber);
        var room = await _repo.GetRoomAsync(request.RoomId);
        if (reason.Length == 0 || slot == null || room == null)
            return new ClassOperationResult(ClassResult.InvalidSchedule, session.ClassId);

        var classRoom = await _repo.GetByIdAsync(session.ClassId);
        var newDate = request.NewDate.Date;
        var busy = await _repo.GetBusyAsync(room.RoomId, classRoom?.TeacherId, newDate, newDate, excludeSessionId: session.SessionId);
        var conflicts = busy.Where(b => b.SlotNumber == slot.SlotNumber).ToList();
        if (conflicts.Count > 0)
            return new ClassOperationResult(ClassResult.ScheduleConflict, session.ClassId, conflicts);

        // Ngày lớp = buổi đầu và buổi cuối sau khi đổi: quy tắc nghiệp vụ nên service tự tính.
        var dates = await _repo.GetOtherSessionDatesAsync(session.ClassId, session.SessionId);
        dates.Add(newDate);
        await _repo.RescheduleAsync(session.SessionId, newDate, slot, room, dates.Min(), dates.Max());

        var sent = await NotifyStudentsAsync(actorUserId, session, newDate, slot, room, reason);
        return new ClassOperationResult(ClassResult.Success, session.ClassId, NotificationSent: sent);
    }

    private async Task<bool> NotifyStudentsAsync(int actorUserId, ClassSessionEditDto session, DateTime newDate, Slot slot, Room room, string reason)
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
