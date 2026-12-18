namespace SIMS.SimsDB.Entities;

// [ENTITY CÂU HỎI QUIZ] - ánh xạ bảng "questions". Thuộc về 1 Assignment loại quiz.
// 3 loại (QuestionType): "mcq" (trắc nghiệm A-D), "code_reading" (đọc code, A-D), "fill_blank" (điền khuyết).
// Câu hỏi của bài quiz: mcq (A-D) hoặc điền khuyết (CorrectText, nhiều đáp án cách nhau bởi |).
public class Question
{
    public int QuestionId { get; set; }
    // Khóa ngoại -> bài tập.
    public int AssignmentId { get; set; }
    // Nội dung câu hỏi.
    public string Content { get; set; } = "";
    public string QuestionType { get; set; } = "mcq";
    // 4 phương án (câu A-D); cần ít nhất 2 phương án.
    public string? OptionA { get; set; }
    public string? OptionB { get; set; }
    public string? OptionC { get; set; }
    public string? OptionD { get; set; }
    // Đáp án đúng của câu A-D: "A" / "B" / "C" / "D".
    public string? CorrectAnswer { get; set; }
    // Giải thích hiện cho SV khi bài bật "Cho xem đáp án".
    public string? Explanation { get; set; }
    // Đáp án câu điền khuyết, nhiều đáp án cách nhau "|", vd "virtual | abstract".
    public string? CorrectText { get; set; }
}
