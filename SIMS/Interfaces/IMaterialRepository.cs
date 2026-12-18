using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

// [INTERFACE REPOSITORY HỌC LIỆU] Cài đặt: SIMS/Repositories/MaterialRepository.cs ; dùng ở MaterialService.
public interface IMaterialRepository
{
    // Học liệu GV đã đăng.
    Task<List<MaterialItemDto>> ListByUploaderAsync(int teacherId);
    // Học liệu theo danh sách môn.
    Task<List<MaterialItemDto>> ListBySubjectsAsync(IReadOnlyCollection<int> subjectIds);
    // Các môn SV đang học.
    Task<List<StudentSubjectDto>> GetStudentSubjectsAsync(int studentId);
    // GV có dạy môn không.
    Task<bool> TeacherTeachesSubjectAsync(int teacherId, int subjectId);
    Task<Material?> FindAsync(int materialId);
    Task AddAsync(Material material);
    Task RemoveAsync(Material material);
}
