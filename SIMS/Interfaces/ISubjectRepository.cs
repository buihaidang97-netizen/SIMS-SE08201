using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface ISubjectRepository
{
    Task<List<SubjectListItemDto>> GetAllAsync();
    Task<Subject?> GetByIdAsync(int id);
    Task<bool> CodeExistsAsync(string code, int excludeSubjectId = 0);
    Task<bool> MajorExistsAsync(int majorId);
    Task<List<SubjectOptionDto>> GetMajorOptionsAsync();
    Task<bool> IsInUseAsync(int subjectId);
    Task AddAsync(Subject subject);
    Task UpdateAsync(Subject subject, int previousMajorId);
    Task DeleteAsync(Subject subject);
}
