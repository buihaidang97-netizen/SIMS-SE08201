using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public class SubjectService : ISubjectService
{
    // Chặn vòng lặp vô hạn nếu dữ liệu cũ trong DB đã lỡ có vòng tiên quyết.
    private const int MaxPrerequisiteDepth = 1000;

    private readonly ISubjectRepository _repo;

    public SubjectService(ISubjectRepository repo)
    {
        _repo = repo;
    }

    /// <summary>Danh sách môn học sắp theo mã, kèm tên ngành và mã môn tiên quyết.</summary>
    public Task<List<SubjectListItemDto>> GetAllAsync() => _repo.GetAllAsync();

    public Task<Subject?> GetByIdAsync(int id) => _repo.GetByIdAsync(id);

    public Task<List<SubjectOptionDto>> GetMajorOptionsAsync() => _repo.GetMajorOptionsAsync();

    /// <summary>Các môn có thể chọn làm tiên quyết; khi sửa thì không gồm chính môn đó.</summary>
    public Task<List<SubjectOptionDto>> GetPrerequisiteOptionsAsync(int excludeSubjectId = 0) =>
        _repo.GetSubjectOptionsAsync(excludeSubjectId);

    /// <summary>Thêm môn học. Mã in hoa không trùng, ngành phải tồn tại, môn tiên quyết phải tồn tại.</summary>
    public async Task<SubjectResult> CreateAsync(Subject subject)
    {
        Normalize(subject);
        subject.SubjectId = 0;

        var invalid = await ValidateAsync(subject);
        if (invalid != null)
            return invalid.Value;

        await _repo.AddAsync(subject);
        return SubjectResult.Success;
    }

    /// <summary>Cập nhật môn học. Ngoài quy tắc như khi thêm, môn tiên quyết không được là chính nó hoặc tạo vòng.</summary>
    public async Task<SubjectResult> UpdateAsync(Subject subject)
    {
        var existing = await _repo.GetByIdAsync(subject.SubjectId);
        if (existing == null)
            return SubjectResult.NotFound;

        Normalize(subject);
        var invalid = await ValidateAsync(subject);
        if (invalid != null)
            return invalid.Value;

        var previousMajorId = existing.MajorId;
        existing.Code = subject.Code;
        existing.Name = subject.Name;
        existing.Credits = subject.Credits;
        existing.MajorId = subject.MajorId;
        existing.PrerequisiteId = subject.PrerequisiteId;
        existing.Description = subject.Description;
        await _repo.UpdateAsync(existing, previousMajorId);
        return SubjectResult.Success;
    }

    /// <summary>Xóa môn học. Chặn khi môn đã mở lớp, có học liệu hoặc đang là tiên quyết của môn khác.</summary>
    public async Task<SubjectResult> DeleteAsync(int id)
    {
        var subject = await _repo.GetByIdAsync(id);
        if (subject == null)
            return SubjectResult.NotFound;

        if (await _repo.IsInUseAsync(id))
            return SubjectResult.InUse;

        await _repo.DeleteAsync(subject);
        return SubjectResult.Success;
    }

    private async Task<SubjectResult?> ValidateAsync(Subject subject)
    {
        if (await _repo.CodeExistsAsync(subject.Code, subject.SubjectId))
            return SubjectResult.DuplicateCode;

        if (!await _repo.MajorExistsAsync(subject.MajorId))
            return SubjectResult.MajorNotFound;

        if (subject.PrerequisiteId is int prerequisiteId && !await IsValidPrerequisiteAsync(subject.SubjectId, prerequisiteId))
            return SubjectResult.InvalidPrerequisite;

        return null;
    }

    // Hợp lệ khi môn tiên quyết tồn tại, khác chính nó và khi đi ngược chuỗi tiên quyết
    // từ nó không quay về môn đang sửa (A cần B, B cần A là vòng).
    private async Task<bool> IsValidPrerequisiteAsync(int subjectId, int prerequisiteId)
    {
        if (prerequisiteId == subjectId || !await _repo.SubjectExistsAsync(prerequisiteId))
            return false;

        if (subjectId == 0)
            return true; // môn mới chưa có môn nào trỏ tới nên không thể tạo vòng

        int? current = prerequisiteId;
        for (var depth = 0; current != null && depth < MaxPrerequisiteDepth; depth++)
        {
            current = await _repo.GetPrerequisiteIdAsync(current.Value);
            if (current == subjectId)
                return false;
        }
        return current == null;
    }

    private static void Normalize(Subject subject)
    {
        subject.Code = (subject.Code ?? "").Trim().ToUpperInvariant();
        subject.Name = (subject.Name ?? "").Trim();
        subject.Description = string.IsNullOrWhiteSpace(subject.Description) ? null : subject.Description.Trim();
    }
}
