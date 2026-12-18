using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;

namespace SIMS.Repositories;

// ============================================================================
// [REPOSITORY HỌC LIỆU]  - truy cập bảng materials (EF Core).
//   - ListByUploaderAsync       : học liệu do 1 GV đăng
//   - ListBySubjectsAsync       : học liệu của các môn (cho SV)
//   - GetStudentSubjectsAsync   : các môn SV đang học (qua lớp Enrollment Active)
//   - TeacherTeachesSubjectAsync: GV có dạy môn này không (phân quyền tải)
//   - FindAsync / AddAsync / RemoveAsync
// ============================================================================
public class MaterialRepository : IMaterialRepository
{
    private readonly SimsDbContext _db;

    public MaterialRepository(SimsDbContext db)
    {
        _db = db;
    }

    public Task<List<MaterialItemDto>> ListByUploaderAsync(int teacherId) =>
        Items(m => m.UserId == teacherId).ToListAsync();

    // subjectIds.Contains(...) -> EF dịch thành SQL "WHERE SubjectId IN (...)".
    public Task<List<MaterialItemDto>> ListBySubjectsAsync(IReadOnlyCollection<int> subjectIds) =>
        Items(m => subjectIds.Contains(m.SubjectId)).ToListAsync();

    // Môn + mã lớp mà SV đang học.
    public Task<List<StudentSubjectDto>> GetStudentSubjectsAsync(int studentId) =>
        (from enrollment in _db.ActiveStudentEnrollments()
         join room in _db.ClassRooms.AsNoTracking() on enrollment.ClassId equals room.ClassId
         join subject in _db.Subjects.AsNoTracking() on room.SubjectId equals subject.SubjectId
         where enrollment.UserId == studentId
         orderby subject.Code, room.Code
         select new StudentSubjectDto(subject.SubjectId, subject.Code, subject.Name, room.Code))
        .ToListAsync();

    public Task<bool> TeacherTeachesSubjectAsync(int teacherId, int subjectId) =>
        _db.ClassRooms.AnyAsync(c => c.TeacherId == teacherId && c.SubjectId == subjectId);

    public Task<Material?> FindAsync(int materialId) =>
        _db.Materials.SingleOrDefaultAsync(m => m.MaterialId == materialId);

    // INSERT học liệu.
    public async Task AddAsync(Material material)
    {
        _db.Materials.Add(material);
        await _db.SaveChangesAsync();
    }

    // DELETE học liệu.
    public async Task RemoveAsync(Material material)
    {
        _db.Materials.Remove(material);
        await _db.SaveChangesAsync();
    }

    // Truy vấn chung: lọc học liệu theo điều kiện truyền vào (Expression) rồi JOIN môn + người đăng -> DTO.
    // Lọc trên entity trước khi chiếu sang DTO: EF không dịch được điều kiện trên tham số constructor của record.
    private IQueryable<MaterialItemDto> Items(Expression<Func<Material, bool>> filter) =>
        from material in _db.Materials.AsNoTracking().Where(filter)
        join subject in _db.Subjects.AsNoTracking() on material.SubjectId equals subject.SubjectId
        join user in _db.Users.AsNoTracking() on material.UserId equals user.UserId
        orderby material.MaterialId descending
        select new MaterialItemDto(material.MaterialId, material.Title, material.Description, subject.SubjectId,
            subject.Code, subject.Name, user.UserId, user.FullName, material.FilePath);
}
