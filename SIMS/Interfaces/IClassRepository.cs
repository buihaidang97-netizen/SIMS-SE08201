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
    /// <summary>Ngày của các buổi khác trong lớp (không tính buổi <paramref name="excludeSessionId"/>).</summary>
    Task<List<DateTime>> GetOtherSessionDatesAsync(int classId, int excludeSessionId);
    /// <summary>Ghi ca/phòng/ngày mới của buổi và ngày bắt đầu/kết thúc mới của lớp trong cùng một giao dịch.</summary>
    Task RescheduleAsync(int sessionId, DateTime newDate, Slot slot, Room room, DateTime classStartDate, DateTime classEndDate);
}
