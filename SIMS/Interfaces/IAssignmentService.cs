// dùng các model, view model
using SIMS.Models;

// khai báo namespace interface
namespace SIMS.Interfaces;

// khai báo các chức năng nghiệp vụ bài tập
public interface IAssignmentService
{
    // lấy dữ liệu trang danh sách bài tập
    Task<AssignmentIndexViewModel> GetIndexAsync(int actorId, bool isAdmin, AssignmentFilter filter);
    // lấy danh sách lớp giảng viên đang dạy
    Task<IReadOnlyList<CourseClassOptionDto>> GetTeacherClassesAsync(int teacherId);
    // lấy dữ liệu form sửa bài tập
    Task<AssignmentFormViewModel?> GetEditFormAsync(int teacherId, int assignmentId);
    // lấy dữ liệu trang chi tiết bài tập
    Task<AssignmentDetailsViewModel?> GetDetailsAsync(int actorId, bool isAdmin, int assignmentId);
    // tạo bài tập mới và gửi thông báo cho sinh viên
    Task<CourseworkResult> CreateAsync(int teacherId, AssignmentSaveRequest request, UploadedFile? attachment, CancellationToken cancellationToken = default);
    // sửa bài tập
    Task<CourseworkResult> UpdateAsync(int teacherId, AssignmentSaveRequest request, UploadedFile? attachment);

    // xóa bài tập (chỉ khi chưa có sinh viên nộp)
    Task<CourseworkResult> DeleteAsync(int teacherId, int assignmentId);

    // mở file đề bài tập để tải về
    Task<StoredFile?> OpenAttachmentAsync(int actorId, string role, int assignmentId);
}
