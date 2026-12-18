namespace SIMS.SimsDB.Entities;

// [ENTITY CHI TIẾT BÀI NỘP QUIZ] - ánh xạ bảng "submission_details": mỗi dòng = câu trả lời của SV cho 1 câu hỏi.
// Câu trả lời của sinh viên cho từng câu hỏi quiz.
public class SubmissionDetail
{
    public int DetailId { get; set; }
    // Khóa ngoại -> bài nộp.
    public int SubmissionId { get; set; }
    // Khóa ngoại -> câu hỏi.
    public int QuestionId { get; set; }
    // Câu A-D: chữ cái SV chọn (null = bỏ trống).
    public string? SelectedOption { get; set; }
    // Câu điền khuyết: chữ SV nhập (<= 500 ký tự).
    public string? AnswerText { get; set; }
}
