using SIMS.Models;

namespace SIMS.Interfaces;

/// <summary>Giảng viên giao bài (tự luận/quiz) cho lớp mình phụ trách; Admin chỉ xem.</summary>
public interface IAssignmentService
{
    Task<AssignmentIndexViewModel> GetIndexAsync(int actorId, bool isAdmin, AssignmentFilter filter);
    Task<IReadOnlyList<CourseClassOptionDto>> GetTeacherClassesAsync(int teacherId);
    Task<AssignmentFormViewModel?> GetEditFormAsync(int teacherId, int assignmentId);
    Task<AssignmentDetailsViewModel?> GetDetailsAsync(int actorId, bool isAdmin, int assignmentId);
    Task<CourseworkResult> CreateAsync(int teacherId, AssignmentSaveRequest request, UploadedFile? attachment, CancellationToken cancellationToken = default);
    Task<CourseworkResult> UpdateAsync(int teacherId, AssignmentSaveRequest request, UploadedFile? attachment);

    /// <summary>Xóa bài tập của lớp mình khi chưa có sinh viên nộp bài.</summary>
    Task<CourseworkResult> DeleteAsync(int teacherId, int assignmentId);

    /// <summary>File đề bài: giảng viên phụ trách, Admin hoặc sinh viên đang học lớp được tải.</summary>
    Task<StoredFile?> OpenAttachmentAsync(int actorId, string role, int assignmentId);
}
