using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Interfaces;

/// <summary>Truy cập bài tập, câu hỏi quiz và thông tin lớp liên quan. Không chứa quy tắc nghiệp vụ.</summary>
public interface IAssignmentRepository
{
    /// <summary>Lớp do giảng viên phụ trách; teacherId null = mọi lớp (Admin).</summary>
    Task<List<CourseClassOptionDto>> GetClassOptionsAsync(int? teacherId);

    /// <summary>Exists = lớp có tồn tại; TeacherId = giảng viên đang phụ trách (null nếu chưa phân công).</summary>
    Task<(bool Exists, int? TeacherId)> GetClassOwnerAsync(int classId);

    Task<List<AssignmentListItemDto>> ListAsync(int? teacherId, AssignmentFilter filter);
    Task<AssignmentDetailDto?> GetDetailAsync(int assignmentId);
    Task<AssignmentCountsDto> GetCountsAsync(int assignmentId, int classId);
    Task<List<Question>> GetQuestionsAsync(int assignmentId);
    Task<bool> HasSubmissionsAsync(int assignmentId);

    /// <summary>Entity có tracking để sửa rồi gọi UpdateAsync/SaveChangesAsync.</summary>
    Task<Assignment?> FindAsync(int assignmentId);

    /// <summary>Lưu bài tập và câu hỏi trong một transaction (commit xong mới trả về).</summary>
    Task AddAsync(Assignment assignment, IReadOnlyList<Question> questions);

    /// <summary>Lưu thay đổi bài tập; replaceQuestions khác null thì xóa câu cũ và thêm câu mới cùng transaction.</summary>
    Task UpdateAsync(Assignment assignment, IReadOnlyList<Question>? replaceQuestions);

    /// <summary>Xóa bài tập cùng câu hỏi và dữ liệu thông báo/nhắc hạn của nó trong một transaction.</summary>
    Task DeleteAsync(Assignment assignment);

    Task SaveChangesAsync();

    /// <summary>User có role STUDENT và ghi danh Active (so sánh ordinal) ở lớp.</summary>
    Task<bool> IsActiveStudentAsync(int studentId, int classId);
}
