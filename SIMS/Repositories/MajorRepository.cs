using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

public class MajorRepository : IMajorRepository
{
    private readonly SimsDbContext _db;

    public MajorRepository(SimsDbContext db)
    {
        _db = db;
    }

    public Task<List<MajorListItemDto>> GetAllWithCountsAsync() =>
        _db.Majors.AsNoTracking()
            .OrderBy(m => m.Code)
            .Select(m => new MajorListItemDto(
                m.MajorId,
                m.Code,
                m.Name,
                m.Description,
                _db.Subjects.Count(s => s.MajorId == m.MajorId),
                _db.Users.Count(u => u.MajorId == m.MajorId && u.Role == Roles.Student)))
            .ToListAsync();

    public Task<Major?> GetByIdAsync(int id) =>
        _db.Majors.FirstOrDefaultAsync(m => m.MajorId == id);

    // So sánh không phân biệt hoa/thường để InMemory (test) hành xử giống collation SQL Server.
    public Task<bool> CodeExistsAsync(string code, int excludeMajorId = 0)
    {
        var normalized = code.ToUpper();
        return _db.Majors.AnyAsync(m => m.MajorId != excludeMajorId && m.Code.ToUpper() == normalized);
    }

    // Mọi bảng có FK Restrict trỏ tới majors (xem SimsDbContext); còn dữ liệu thì không xóa được.
    public async Task<bool> IsInUseAsync(int majorId) =>
        await _db.Users.AnyAsync(u => u.MajorId == majorId)
        || await _db.Subjects.AnyAsync(s => s.MajorId == majorId)
        || await _db.MajorSubjects.AnyAsync(ms => ms.MajorId == majorId)
        || await _db.ClassRooms.AnyAsync(c => c.MajorId == majorId)
        || await _db.Announcements.AnyAsync(a => a.MajorId == majorId);

    public async Task AddAsync(Major major)
    {
        _db.Majors.Add(major);
        await _db.SaveChangesAsync();
    }

    public async Task UpdateAsync(Major major)
    {
        _db.Majors.Update(major);
        await _db.SaveChangesAsync();
    }

    public async Task DeleteAsync(Major major)
    {
        _db.Majors.Remove(major);
        await _db.SaveChangesAsync();
    }
}
