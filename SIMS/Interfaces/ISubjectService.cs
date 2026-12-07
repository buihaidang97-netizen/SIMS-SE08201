using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface ISubjectService
{
    Task<List<SubjectListItemDto>> GetAllAsync();
    Task<Subject?> GetByIdAsync(int id);
    Task<List<SubjectOptionDto>> GetMajorOptionsAsync();
    Task<List<SubjectOptionDto>> GetPrerequisiteOptionsAsync(int excludeSubjectId = 0);
    Task<SubjectResult> CreateAsync(Subject subject);
    Task<SubjectResult> UpdateAsync(Subject subject);
    Task<SubjectResult> DeleteAsync(int id);
}
