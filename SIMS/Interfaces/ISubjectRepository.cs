using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface ISubjectRepository
{
    Task<List<SubjectListItemDto>> GetAllAsync();
    Task<Subject?> GetByIdAsync(int id);
    Task<bool> CodeExistsAsync(string code, int excludeSubjectId = 0);
    Task<bool> MajorExistsAsync(int majorId);
    Task<bool> SubjectExistsAsync(int subjectId);
    Task<int?> GetPrerequisiteIdAsync(int subjectId);
    Task<List<SubjectOptionDto>> GetMajorOptionsAsync();
    Task<List<SubjectOptionDto>> GetSubjectOptionsAsync(int excludeSubjectId = 0);
    Task<bool> IsInUseAsync(int subjectId);
    Task AddAsync(Subject subject);
    Task UpdateAsync(Subject subject, int previousMajorId);
    Task DeleteAsync(Subject subject);
}
