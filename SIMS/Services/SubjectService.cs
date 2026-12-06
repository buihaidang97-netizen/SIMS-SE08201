using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Services;

public class SubjectService : ISubjectService
{
    private readonly ISubjectRepository _repo;

    public SubjectService(ISubjectRepository repo)
    {
        _repo = repo;
    }

    /// <summary>Danh sách môn học sắp theo mã, kèm tên ngành.</summary>
    public Task<List<SubjectListItemDto>> GetAllAsync() => _repo.GetAllAsync();

    public Task<Subject?> GetByIdAsync(int id) => _repo.GetByIdAsync(id);

    public Task<List<SubjectOptionDto>> GetMajorOptionsAsync() => _repo.GetMajorOptionsAsync();

    /// <summary>Thêm môn học. Mã chuẩn hóa in hoa, không trùng môn khác; chuyên ngành phải tồn tại.</summary>
    public async Task<SubjectResult> CreateAsync(Subject subject)
    {
        Normalize(subject);
        subject.SubjectId = 0;
        subject.PrerequisiteId = null;

        var invalid = await ValidateAsync(subject);
        if (invalid != null)
            return invalid.Value;

        await _repo.AddAsync(subject);
        return SubjectResult.Success;
    }

    /// <summary>Cập nhật mã/tên/tín chỉ/ngành/mô tả theo cùng quy tắc như khi thêm (giữ mã của chính nó là hợp lệ).</summary>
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
        existing.Description = subject.Description;
        await _repo.UpdateAsync(existing, previousMajorId);
        return SubjectResult.Success;
    }

    /// <summary>Xóa môn học. Chặn khi môn đã mở lớp hoặc có học liệu.</summary>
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

        return null;
    }

    private static void Normalize(Subject subject)
    {
        subject.Code = (subject.Code ?? "").Trim().ToUpperInvariant();
        subject.Name = (subject.Name ?? "").Trim();
        subject.Description = string.IsNullOrWhiteSpace(subject.Description) ? null : subject.Description.Trim();
    }
}
