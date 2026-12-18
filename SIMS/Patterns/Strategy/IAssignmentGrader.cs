namespace SIMS.Patterns.Strategy;

// ============================================================================
// [STRATEGY PATTERN - INTERFACE CHIẾN LƯỢC]  *** Thầy hỏi "Strategy ở đâu" thì chỉ thư mục Patterns/Strategy ***
// Các thành phần của pattern trong project:
//   - Strategy (interface)  : IAssignmentGrader (file này)
//   - Concrete Strategy     : EssayGrader (chấm tự luận), QuizGrader (chấm quiz tự động)
//   - Context               : GradingService.Grade() - chọn grader theo loại bài rồi gọi grader.Grade(input)
//   - Đăng ký DI            : Program.cs (AddSingleton<IAssignmentGrader, EssayGrader>() và AddSingleton<IAssignmentGrader, QuizGrader>())
//   - Dữ liệu vào / ra      : GradingInput / GradeOutcome
// Lợi ích: thêm loại bài mới (vd "code") chỉ cần thêm class mới -> tuân thủ Open/Closed Principle.
// ============================================================================

/// <summary>
/// Strategy chấm bài: mỗi loại bài (Assignment.Type) có một cách chấm riêng.
/// Thêm loại bài mới = thêm class cài interface này và đăng ký DI, không sửa GradingService (OCP).
/// </summary>
public interface IAssignmentGrader
{
    /// <summary>Loại bài mà grader này phụ trách, so khớp không phân biệt hoa thường với Assignment.Type.</summary>
    string AssignmentType { get; }

    // Hàm chấm: nhận dữ liệu chung, trả kết quả chấm.
    GradeOutcome Grade(GradingInput input);
}
