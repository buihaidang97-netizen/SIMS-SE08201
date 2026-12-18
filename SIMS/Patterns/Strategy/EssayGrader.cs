using SIMS.Models;

namespace SIMS.Patterns.Strategy;

// ============================================================================
// [STRATEGY PATTERN - CHIẾN LƯỢC CỤ THỂ #1: CHẤM TỰ LUẬN]
// Vai trò trong pattern: "Concrete Strategy" - cài đặt interface IAssignmentGrader.
// Được GradingService.Grade() chọn khi Assignment.Type == "Essay" (so không phân biệt hoa thường).
// Cách chấm: điểm do GIẢNG VIÊN NHẬP tay ở trang /Grading/Submission, class này chỉ KIỂM TRA hợp lệ:
//   - bắt buộc có điểm, không phải NaN
//   - 0 <= điểm <= MaxScore (thang điểm của bài)
//   - làm tròn 2 chữ số thập phân
// ============================================================================

/// <summary>Chấm tự luận: điểm do giảng viên nhập, chỉ kiểm tra nằm trong thang 0..MaxScore.</summary>
public sealed class EssayGrader : IAssignmentGrader
{
    // Khóa để GradingService nhận ra grader này phụ trách loại "Essay".
    public string AssignmentType => AssignmentTypes.Essay;

    public GradeOutcome Grade(GradingInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        // Chưa nhập điểm -> ném lỗi (GradingService bắt lại và hiện thông báo cho GV).
        if (input.ManualScore is not { } score || double.IsNaN(score))
            throw new ArgumentException("Bài tự luận cần giảng viên nhập điểm.", nameof(input));
        // Điểm ngoài khoảng 0..MaxScore -> ném lỗi.
        if (score < 0 || score > input.MaxScore)
            throw new ArgumentOutOfRangeException(nameof(input), $"Điểm phải từ 0 đến {input.MaxScore:0.##}.");

        // Hợp lệ -> trả kết quả (tự luận không có CorrectCount/Correctness).
        return new GradeOutcome(Math.Round(score, 2, MidpointRounding.AwayFromZero));
    }
}
