// khai báo namespace model
namespace SIMS.Models;

// dữ liệu một dòng trong danh sách bài tập
public sealed record AssignmentListItemDto(
    // mã bài tập
    int AssignmentId,
    // tiêu đề bài tập
    string Title,
    // loại bài tập
    string Type,
    // mã lớp
    int ClassId,
    // mã lớp hiển thị
    string ClassCode,
    // tên môn học
    string SubjectName,
    // hạn nộp
    DateTime Deadline,
    // thang điểm
    double MaxScore,
    // sĩ số lớp
    int StudentCount,
    // số bài đã nộp
    int SubmittedCount,
    // số bài đã chấm
    int GradedCount)
{
    // bài tập còn hạn nộp hay không
    public bool IsOpen { get; init; }
}
