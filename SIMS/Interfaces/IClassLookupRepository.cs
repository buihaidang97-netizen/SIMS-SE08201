using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

/// <summary>Tra cứu dữ liệu tham chiếu khi mở lớp / đổi lịch: giảng viên, phòng, ca học.</summary>
public interface IClassLookupRepository
{
    Task<User?> GetUserAsync(int userId);
    Task<Room?> GetRoomAsync(int roomId);
    Task<Slot?> GetSlotAsync(int slotNumber);
    Task<List<Slot>> GetSlotsAsync();
}
