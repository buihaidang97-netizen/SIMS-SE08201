using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public class MajorService : IMajorService
{
    private readonly IMajorRepository _repo;

    public MajorService(IMajorRepository repo)
    {
        _repo = repo;
    }

    /// <summary>Danh sách chuyên ngành sắp theo mã, kèm số môn và số sinh viên.</summary>
    public Task<List<MajorListItemDto>> GetAllAsync() => _repo.GetAllWithCountsAsync();

    public Task<Major?> GetByIdAsync(int id) => _repo.GetByIdAsync(id);

    /// <summary>Thêm chuyên ngành. Mã được chuẩn hóa in hoa và không được trùng ngành khác.</summary>
    public async Task<MajorResult> CreateAsync(Major major)
    {
        Normalize(major);
        if (await _repo.CodeExistsAsync(major.Code))
            return MajorResult.DuplicateCode;

        major.MajorId = 0;
        await _repo.AddAsync(major);
        return MajorResult.Success;
    }

    /// <summary>Cập nhật mã/tên/mô tả. Giữ nguyên mã của chính nó thì hợp lệ, trùng mã ngành khác thì từ chối.</summary>
    public async Task<MajorResult> UpdateAsync(Major major)
    {
        var existing = await _repo.GetByIdAsync(major.MajorId);
        if (existing == null)
            return MajorResult.NotFound;

        Normalize(major);
        if (await _repo.CodeExistsAsync(major.Code, major.MajorId))
            return MajorResult.DuplicateCode;

        existing.Code = major.Code;
        existing.Name = major.Name;
        existing.Description = major.Description;
        await _repo.UpdateAsync(existing);
        return MajorResult.Success;
    }

    /// <summary>Xóa chuyên ngành. Chặn khi ngành còn môn, sinh viên, lớp hoặc thông báo tham chiếu.</summary>
    public async Task<MajorResult> DeleteAsync(int id)
    {
        var major = await _repo.GetByIdAsync(id);
        if (major == null)
            return MajorResult.NotFound;

        if (await _repo.IsInUseAsync(id))
            return MajorResult.InUse;

        await _repo.DeleteAsync(major);
        return MajorResult.Success;
    }

    private static void Normalize(Major major)
    {
        major.Code = (major.Code ?? "").Trim().ToUpperInvariant();
        major.Name = (major.Name ?? "").Trim();
        major.Description = string.IsNullOrWhiteSpace(major.Description) ? null : major.Description.Trim();
    }
}
