using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface IClassService
{
    Task<List<ClassListItemDto>> GetAllAsync();
    Task<ClassDetailDto?> GetDetailAsync(int classId);
    Task<ClassRoom?> GetByIdAsync(int classId);
    Task<ClassFormOptions> GetFormOptionsAsync();
    Task<List<ScheduleConflictDto>> GetBusyAsync(int? roomId, int? teacherId, DateTime from, DateTime to, int? excludeClassId = null);

    Task<ClassOperationResult> CreateAsync(ClassRoom info, ClassScheduleRequest schedule);
    Task<ClassOperationResult> UpdateAsync(ClassRoom info);
    Task<ClassResult> DeleteAsync(int classId);

    Task<ClassSessionEditDto?> GetSessionAsync(int sessionId);
    Task<ClassOperationResult> RescheduleAsync(int actorUserId, RescheduleRequest request);
}
