using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface IClassRepository
{
    Task<List<ClassListItemDto>> GetListAsync(DateTime today);
    Task<ClassDetailDto?> GetDetailAsync(int classId);
    Task<ClassRoom?> GetByIdAsync(int classId);
    Task<ClassFormOptions> GetFormOptionsAsync();

    Task<bool> CodeExistsAsync(string code, int excludeClassId = 0);
    Task<bool> MajorExistsAsync(int majorId);
    Task<int?> GetSubjectMajorIdAsync(int subjectId);
    Task<User?> GetUserAsync(int userId);
    Task<Room?> GetRoomAsync(int roomId);
    Task<Slot?> GetSlotAsync(int slotNumber);
    Task<List<Slot>> GetSlotsAsync();

    /// <summary>Buổi của lớp khác trong khoảng ngày trùng phòng hoặc trùng giảng viên.</summary>
    Task<List<ScheduleConflictDto>> GetBusyAsync(int? roomId, int? teacherId, DateTime from, DateTime to,
        int? excludeClassId = null, int? excludeSessionId = null);

    Task<int> CountActiveStudentsAsync(int classId);
    Task<List<PlannedSession>> GetSessionSlotsFromAsync(int classId, DateTime fromDate);
    Task<bool> HasRelatedDataAsync(int classId);

    Task AddAsync(ClassRoom classRoom, IReadOnlyList<ClassSession> sessions);
    Task UpdateAsync(ClassRoom classRoom);
    Task DeleteAsync(ClassRoom classRoom);

    Task<ClassSessionEditDto?> GetSessionEditAsync(int sessionId);
    Task RescheduleAsync(int sessionId, DateTime newDate, Slot slot, Room room);
}
