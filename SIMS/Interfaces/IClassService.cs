using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface IClassService
{
    Task<List<ClassListItemDto>> GetAllAsync();
    /// <summary>Danh sách cho trang Quản lý lớp học: tìm mã lớp/môn/giảng viên, lọc ngành + môn + học kỳ, bộ lọc nhanh kèm số đếm.</summary>
    Task<ClassListViewModel> GetListAsync(string? search, int? major = null, int? subject = null, string? semester = null,
        ClassQuickFilter filter = ClassQuickFilter.All);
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
