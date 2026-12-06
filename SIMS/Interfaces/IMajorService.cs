using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface IMajorService
{
    Task<List<MajorListItemDto>> GetAllAsync();
    Task<Major?> GetByIdAsync(int id);
    Task<MajorResult> CreateAsync(Major major);
    Task<MajorResult> UpdateAsync(Major major);
    Task<MajorResult> DeleteAsync(int id);
}
