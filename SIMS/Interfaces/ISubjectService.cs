using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface ISubjectService
{
    Task<List<SubjectListItemDto>> GetAllAsync();
    /// <summary>Danh sách cho trang Quản lý môn học: tìm mã/tên/mô tả, lọc ngành + tín chỉ, bộ lọc nhanh kèm số đếm.</summary>
    Task<SubjectListViewModel> GetListAsync(string? search, int? major = null, int? credits = null, SubjectQuickFilter filter = SubjectQuickFilter.All);
    Task<Subject?> GetByIdAsync(int id);
    Task<List<SubjectOptionDto>> GetMajorOptionsAsync();
    Task<List<SubjectOptionDto>> GetPrerequisiteOptionsAsync(int excludeSubjectId = 0);
    Task<SubjectResult> CreateAsync(Subject subject);
    Task<SubjectResult> UpdateAsync(Subject subject);
    Task<SubjectResult> DeleteAsync(int id);
}
