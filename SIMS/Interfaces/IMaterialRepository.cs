using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

public interface IMaterialRepository
{
    Task<List<MaterialItemDto>> ListByUploaderAsync(int teacherId);
    Task<List<MaterialItemDto>> ListBySubjectsAsync(IReadOnlyCollection<int> subjectIds);
    Task<List<StudentSubjectDto>> GetStudentSubjectsAsync(int studentId);
    Task<bool> TeacherTeachesSubjectAsync(int teacherId, int subjectId);
    Task<Material?> FindAsync(int materialId);
    Task AddAsync(Material material);
    Task RemoveAsync(Material material);
}
