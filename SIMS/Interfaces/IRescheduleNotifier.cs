using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

/// <summary>Báo cho sinh viên của lớp biết một buổi học đã được đổi lịch.</summary>
public interface IRescheduleNotifier
{
    /// <summary>Gửi thông báo; trả false khi không gửi được (không bao giờ ném lỗi làm mất thay đổi lịch).</summary>
    Task<bool> NotifyAsync(int actorUserId, ClassSessionEditDto session, DateTime newDate, Slot slot, Room room, string reason);
}
