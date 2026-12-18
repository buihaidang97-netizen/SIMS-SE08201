namespace SIMS.Models;

// [1 DÒNG BÀI TẬP PHÍA SV] VisibleScore/VisibleFeedback trả null nếu chưa được xem điểm -> view không lộ điểm trước khi công bố.
/// <summary>
/// Dòng bài tập phía sinh viên. Điểm tự luận chỉ hiện sau khi giảng viên công bố;
/// điểm quiz tự chấm hiện ngay sau khi nộp.
/// </summary>
public sealed record StudentAssignmentItem(StudentAssignmentRowDto Row, bool IsOpen, bool ScoreVisible)
{
    public bool HasSubmitted => Row.SubmissionId.HasValue;
    public double? VisibleScore => ScoreVisible ? Row.Score : null;
    public string? VisibleFeedback => ScoreVisible ? Row.Feedback : null;
}
