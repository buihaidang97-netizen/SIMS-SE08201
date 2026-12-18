// khai báo namespace model
namespace SIMS.Models;

// dữ liệu cho trang chi tiết bài tập
public sealed class AssignmentDetailsViewModel
{
    // thông tin bài tập
    public required AssignmentDetailDto Assignment { get; init; }
    // thống kê sĩ số, đã nộp, đã chấm
    public required AssignmentCountsDto Counts { get; init; }
    // danh sách câu hỏi trắc nghiệm kèm đáp án
    public IReadOnlyList<QuizQuestionViewModel> Questions { get; init; } = [];
    // được phép sửa, xóa, chấm bài (giảng viên)
    public bool CanManage { get; init; }
}
