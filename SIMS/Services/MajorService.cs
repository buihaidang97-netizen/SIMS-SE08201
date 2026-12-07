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

    /// <summary>
    /// Lọc theo từ khóa trước, đếm số ngành của từng chip trên tập đó, rồi mới áp chip và sắp xếp.
    /// </summary>
    public async Task<MajorListViewModel> GetListAsync(string? search, MajorSort sort = MajorSort.Code, MajorQuickFilter filter = MajorQuickFilter.All)
    {
        if (!Enum.IsDefined(filter)) filter = MajorQuickFilter.All;
        if (!Enum.IsDefined(sort)) sort = MajorSort.Code;
        search = ListSearch.Normalize(search);
        var all = await _repo.GetAllWithCountsAsync();
        var matched = all.Where(m => ListSearch.Matches(search, m.Code, m.Name, m.Description)).ToList();
        var counts = Enum.GetValues<MajorQuickFilter>().ToDictionary(f => f, f => matched.Count(m => Is(m, f)));
        var rows = matched.Where(m => Is(m, filter));
        rows = sort switch
        {
            MajorSort.MostStudents => rows.OrderByDescending(m => m.StudentCount).ThenBy(m => m.Code),
            MajorSort.MostSubjects => rows.OrderByDescending(m => m.SubjectCount).ThenBy(m => m.Code),
            _ => rows.OrderBy(m => m.Code)
        };
        return new MajorListViewModel(rows.ToList(), search, sort, filter, counts, all.Count);
    }

    private static bool Is(MajorListItemDto m, MajorQuickFilter filter) => filter switch
    {
        MajorQuickFilter.HasStudents => m.StudentCount > 0,
        MajorQuickFilter.NoSubjects => m.SubjectCount == 0,
        MajorQuickFilter.Empty => m.SubjectCount == 0 && m.StudentCount == 0,
        _ => true
    };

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
