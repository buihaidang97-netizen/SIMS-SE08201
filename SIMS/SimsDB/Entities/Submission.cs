namespace SIMS.SimsDB.Entities;

// ============================================================================
// [ENTITY BÀI NỘP]  - ánh xạ bảng "submissions".
// Ràng buộc UNIQUE (UserId, AssignmentId): mỗi SV chỉ có 1 bài nộp cho 1 bài tập (chống nộp trùng).
// Quan hệ: 1 Bài nộp - N SubmissionDetail (câu trả lời quiz).
// ============================================================================
public class Submission
{
    // Khóa chính.
    public int SubmissionId { get; set; }
    // Khóa ngoại -> bài tập.
    public int AssignmentId { get; set; }
    // Khóa ngoại -> sinh viên nộp bài.
    public int UserId { get; set; }
    // Tự luận: ghi chú của SV (<= 2000); Quiz: tóm tắt "Trắc nghiệm: x/y câu đúng".
    public string Content { get; set; } = "";
    // Thời điểm nộp (nộp lại thì cập nhật).
    public DateTime SubmittedAt { get; set; } = DateTime.Now;
    // Điểm (số thực); null = CHƯA CHẤM.
    public double? Score { get; set; }
    // Đường dẫn file PDF SV nộp (tự luận).
    public string? SubmitFilePath { get; set; }
    // Đường dẫn file PDF "bài đã vẽ chấm" do GV tạo (uploads/graded/).
    public string? GradedCanvasPath { get; set; }
    // Cột dự phòng (chưa dùng).
    public string? OtherFilePath { get; set; }
    // Nhận xét của GV (<= 2000).
    public string? Feedback { get; set; }
    // Thời điểm chấm.
    public DateTime? GradedAt { get; set; }
}
