using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public class ClassSessionService : IClassSessionService
{
    private readonly IClassRepository _repo;
    private readonly IClassLookupRepository _lookup;
    private readonly IRescheduleNotifier _notifier;
    private readonly TimeProvider _clock;

    public ClassSessionService(IClassRepository repo, IClassLookupRepository lookup, IRescheduleNotifier notifier, TimeProvider clock)
    {
        _repo = repo;
        _lookup = lookup;
        _notifier = notifier;
        _clock = clock;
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
        var slot = await _lookup.GetSlotAsync(request.SlotNumber);
        var room = await _lookup.GetRoomAsync(request.RoomId);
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

        var sent = await _notifier.NotifyAsync(actorUserId, session, newDate, slot, room, reason);
        return new ClassOperationResult(ClassResult.Success, session.ClassId, NotificationSent: sent);
    }
}
