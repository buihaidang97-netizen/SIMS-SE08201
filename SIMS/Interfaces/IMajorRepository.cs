using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface IMajorRepository
{
    Task<List<MajorListItemDto>> GetAllWithCountsAsync();
    Task<Major?> GetByIdAsync(int id);
    Task<bool> CodeExistsAsync(string code, int excludeMajorId = 0);
    Task<bool> IsInUseAsync(int majorId);
    Task AddAsync(Major major);
    Task UpdateAsync(Major major);
    Task DeleteAsync(Major major);
}
