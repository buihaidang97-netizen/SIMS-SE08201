using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface IMajorService
{
    Task<List<MajorListItemDto>> GetAllAsync();
    /// <summary>Danh sách cho trang Quản lý chuyên ngành: tìm theo mã/tên/mô tả, sắp xếp, bộ lọc nhanh kèm số đếm.</summary>
    Task<MajorListViewModel> GetListAsync(string? search, MajorSort sort = MajorSort.Code, MajorQuickFilter filter = MajorQuickFilter.All);
    Task<Major?> GetByIdAsync(int id);
    Task<MajorResult> CreateAsync(Major major);
    Task<MajorResult> UpdateAsync(Major major);
    Task<MajorResult> DeleteAsync(int id);
}
