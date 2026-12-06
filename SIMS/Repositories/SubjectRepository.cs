using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

// Subject.MajorId là nguồn chính của quan hệ ngành–môn; bảng majors_subjects luôn được giữ
// đúng 1 dòng khớp với nó trong cùng giao dịch khi thêm/sửa/xóa môn.
public class SubjectRepository : ISubjectRepository
{
    private readonly SimsDbContext _db;

    public SubjectRepository(SimsDbContext db)
    {
        _db = db;
    }

    public Task<List<SubjectListItemDto>> GetAllAsync() =>
        (from s in _db.Subjects.AsNoTracking()
         join m in _db.Majors.AsNoTracking() on s.MajorId equals m.MajorId
         join p in _db.Subjects.AsNoTracking() on s.PrerequisiteId equals (int?)p.SubjectId into prereq
         from p in prereq.DefaultIfEmpty()
         orderby s.Code
         select new SubjectListItemDto(s.SubjectId, s.Code, s.Name, s.Description, s.Credits, m.Name, p == null ? null : p.Code))
        .ToListAsync();

    public Task<Subject?> GetByIdAsync(int id) =>
        _db.Subjects.FirstOrDefaultAsync(s => s.SubjectId == id);

    // So sánh không phân biệt hoa/thường để InMemory (test) hành xử giống collation SQL Server.
    public Task<bool> CodeExistsAsync(string code, int excludeSubjectId = 0)
    {
        var normalized = code.ToUpper();
        return _db.Subjects.AnyAsync(s => s.SubjectId != excludeSubjectId && s.Code.ToUpper() == normalized);
    }

    public Task<bool> MajorExistsAsync(int majorId) =>
        _db.Majors.AnyAsync(m => m.MajorId == majorId);

    public Task<bool> SubjectExistsAsync(int subjectId) =>
        _db.Subjects.AnyAsync(s => s.SubjectId == subjectId);

    public Task<int?> GetPrerequisiteIdAsync(int subjectId) =>
        _db.Subjects.Where(s => s.SubjectId == subjectId).Select(s => s.PrerequisiteId).FirstOrDefaultAsync();

    public Task<List<SubjectOptionDto>> GetMajorOptionsAsync() =>
        _db.Majors.AsNoTracking()
            .OrderBy(m => m.Code)
            .Select(m => new SubjectOptionDto(m.MajorId, m.Code + " — " + m.Name))
            .ToListAsync();

    public Task<List<SubjectOptionDto>> GetSubjectOptionsAsync(int excludeSubjectId = 0) =>
        _db.Subjects.AsNoTracking()
            .Where(s => s.SubjectId != excludeSubjectId)
            .OrderBy(s => s.Code)
            .Select(s => new SubjectOptionDto(s.SubjectId, s.Code + " — " + s.Name))
            .ToListAsync();

    // Các bảng có FK Restrict tới subjects. Dòng majors_subjects của chính môn không tính vì xóa kèm.
    public async Task<bool> IsInUseAsync(int subjectId) =>
        await _db.ClassRooms.AnyAsync(c => c.SubjectId == subjectId)
        || await _db.Materials.AnyAsync(m => m.SubjectId == subjectId)
        || await _db.Subjects.AnyAsync(s => s.PrerequisiteId == subjectId);

    public Task AddAsync(Subject subject) => InTransactionAsync(async () =>
    {
        _db.Subjects.Add(subject);
        await _db.SaveChangesAsync();

        _db.MajorSubjects.Add(new MajorSubject { MajorId = subject.MajorId, SubjectId = subject.SubjectId });
        await _db.SaveChangesAsync();
    });

    public Task UpdateAsync(Subject subject, int previousMajorId) => InTransactionAsync(async () =>
    {
        _db.Subjects.Update(subject);

        if (previousMajorId != subject.MajorId)
        {
            var oldLinks = await _db.MajorSubjects
                .Where(ms => ms.SubjectId == subject.SubjectId && ms.MajorId == previousMajorId)
                .ToListAsync();
            _db.MajorSubjects.RemoveRange(oldLinks);
        }

        var hasLink = await _db.MajorSubjects
            .AnyAsync(ms => ms.SubjectId == subject.SubjectId && ms.MajorId == subject.MajorId);
        if (!hasLink)
            _db.MajorSubjects.Add(new MajorSubject { MajorId = subject.MajorId, SubjectId = subject.SubjectId });

        await _db.SaveChangesAsync();
    });

    public Task DeleteAsync(Subject subject) => InTransactionAsync(async () =>
    {
        var links = await _db.MajorSubjects.Where(ms => ms.SubjectId == subject.SubjectId).ToListAsync();
        _db.MajorSubjects.RemoveRange(links);
        _db.Subjects.Remove(subject);
        await _db.SaveChangesAsync();
    });

    // SQL Server: bọc trong giao dịch để môn và majors_subjects luôn khớp.
    // InMemory (unit test) không hỗ trợ giao dịch nên chạy thẳng.
    private async Task InTransactionAsync(Func<Task> work)
    {
        if (!_db.Database.IsRelational())
        {
            await work();
            return;
        }

        await using var transaction = await _db.Database.BeginTransactionAsync();
        await work();
        await transaction.CommitAsync();
    }
}
