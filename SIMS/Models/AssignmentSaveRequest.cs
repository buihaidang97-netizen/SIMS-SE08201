// khai báo namespace model
namespace SIMS.Models;

// dữ liệu tạo hoặc sửa bài tập gửi cho service
public sealed record AssignmentSaveRequest(
    // mã bài tập (trống khi tạo mới)
    int? AssignmentId,
    // lớp được giao bài
    int ClassId,
    // tiêu đề bài tập
    string? Title,
    // loại bài tập
    string? Type,
    // mô tả đề bài
    string? Description,
    // hạn nộp
    DateTime? Deadline,
    // thang điểm
    double MaxScore,
    // cho xem đáp án sau khi nộp
    bool ShowAnswers,
    // gỡ file đề hiện tại
    bool RemoveAttachment,
    // danh sách câu hỏi trắc nghiệm
    IReadOnlyList<QuestionInput> Questions);
