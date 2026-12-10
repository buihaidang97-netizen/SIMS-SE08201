using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface ISubjectRepository
{
    Task<List<SubjectListItemDto>> GetAllAsync();
    /// <summary>Như GetAllAsync, kèm MajorId và số lớp (chưa tính số lớp đang học – xem GetClassSpansAsync).</summary>
    Task<List<SubjectListItemDto>> GetListWithClassCountsAsync();
    /// <summary>Ngày bắt đầu/kết thúc và trạng thái đã lưu của mọi lớp, để service tính lớp đang học.</summary>
    Task<List<SubjectClassSpan>> GetClassSpansAsync();
    Task<Subject?> GetByIdAsync(int id);
    Task<bool> CodeExistsAsync(string code, int excludeSubjectId = 0);
    Task<bool> MajorExistsAsync(int majorId);
    Task<bool> SubjectExistsAsync(int subjectId);
    Task<List<SubjectOptionDto>> GetMajorOptionsAsync();
    Task<List<SubjectOptionDto>> GetSubjectOptionsAsync(int excludeSubjectId = 0);
    Task<bool> IsInUseAsync(int subjectId);
    Task AddAsync(Subject subject);
    Task UpdateAsync(Subject subject, int previousMajorId);
    Task DeleteAsync(Subject subject);
}
