// dùng các model, dto
using SIMS.Models;
// dùng các entity
using SIMS.SimsDB.Entities;

// khai báo namespace interface
namespace SIMS.Interfaces;

// khai báo các hàm đọc/ghi dữ liệu bài tập trong cơ sở dữ liệu
public interface IAssignmentRepository
{
    // lấy danh sách lớp cho ô chọn lớp (giảng viên thấy lớp mình, admin thấy tất cả)
    Task<List<CourseClassOptionDto>> GetClassOptionsAsync(int? teacherId);

    // kiểm tra lớp có tồn tại và ai là giảng viên phụ trách
    Task<(bool Exists, int? TeacherId)> GetClassOwnerAsync(int classId);

    // lấy danh sách bài tập có lọc theo lớp, loại, từ khóa
    Task<List<AssignmentListItemDto>> ListAsync(int? teacherId, AssignmentFilter filter);
    // lấy chi tiết một bài tập
    Task<AssignmentDetailDto?> GetDetailAsync(int assignmentId);
    // đếm sĩ số, số bài đã nộp, số bài đã chấm
    Task<AssignmentCountsDto> GetCountsAsync(int assignmentId, int classId);
    // lấy danh sách câu hỏi trắc nghiệm của bài tập
    Task<List<Question>> GetQuestionsAsync(int assignmentId);
    // kiểm tra bài tập đã có sinh viên nộp chưa
    Task<bool> HasSubmissionsAsync(int assignmentId);

    // tìm bài tập theo id để sửa
    Task<Assignment?> FindAsync(int assignmentId);

    // thêm bài tập mới kèm câu hỏi
    Task AddAsync(Assignment assignment, IReadOnlyList<Question> questions);

    // cập nhật bài tập, có thể thay toàn bộ câu hỏi
    Task UpdateAsync(Assignment assignment, IReadOnlyList<Question>? replaceQuestions);

    // xóa bài tập cùng câu hỏi và thông báo liên quan
    Task DeleteAsync(Assignment assignment);

    // lưu các thay đổi xuống cơ sở dữ liệu
    Task SaveChangesAsync();

    // kiểm tra sinh viên có đang học lớp này không
    Task<bool> IsActiveStudentAsync(int studentId, int classId);
}
