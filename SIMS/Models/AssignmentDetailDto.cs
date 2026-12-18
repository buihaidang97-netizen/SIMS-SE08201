// khai báo namespace model
namespace SIMS.Models;

// dữ liệu chi tiết một bài tập kèm lớp, môn, giảng viên
public sealed record AssignmentDetailDto(
    // mã bài tập
    int AssignmentId,
    // mã lớp
    int ClassId,
    // mã lớp hiển thị
    string ClassCode,
    // mã môn học
    int SubjectId,
    // tên môn học
    string SubjectName,
    // mã giảng viên phụ trách
    int? TeacherId,
    // tên giảng viên phụ trách
    string? TeacherName,
    // tiêu đề bài tập
    string Title,
    // loại bài tập
    string Type,
    // mô tả đề bài
    string? Description,
    // hạn nộp
    DateTime Deadline,
    // thang điểm
    double MaxScore,
    // đường dẫn file đề
    string? AttachmentPath,
    // cho xem đáp án sau khi nộp
    bool ShowAnswers,
    // thời điểm công bố điểm
    DateTime? GradesPublishedAt)
{
    // bài tập còn hạn nộp hay không
    public bool IsOpen { get; init; }
    // bài tập có phải trắc nghiệm không
    public bool IsQuiz => AssignmentTypes.IsQuiz(Type);
    // tên file đề để hiển thị
    public string? AttachmentName => string.IsNullOrEmpty(AttachmentPath) ? null : StoredFileName.Display(AttachmentPath);
}
