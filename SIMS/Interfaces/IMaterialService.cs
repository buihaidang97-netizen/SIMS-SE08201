using SIMS.Models;

namespace SIMS.Interfaces;

// [INTERFACE SERVICE HỌC LIỆU] Cài đặt: SIMS/Services/MaterialService.cs ; dùng ở MaterialController.

/// <summary>Học liệu theo môn: giảng viên đăng/xóa của mình, sinh viên tải học liệu môn đang học.</summary>
public interface IMaterialService
{
    Task<TeacherMaterialsViewModel> GetTeacherPageAsync(int teacherId, string? search, int? subjectId);
    Task<CourseworkResult> UploadAsync(int teacherId, int classId, string? title, string? description, UploadedFile? file);
    Task<CourseworkResult> DeleteAsync(int teacherId, int materialId);
    Task<StudentMaterialsViewModel> GetStudentPageAsync(int studentId, string? search, int? subjectId);
    Task<StoredFile?> OpenAsync(int actorId, string role, int materialId);
}
