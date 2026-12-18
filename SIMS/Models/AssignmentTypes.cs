// khai báo namespace model
namespace SIMS.Models;

// các loại bài tập
public static class AssignmentTypes
{
    // loại tự luận
    public const string Essay = "Essay";
    // loại trắc nghiệm
    public const string Quiz = "Quiz";

    // danh sách các loại bài tập hợp lệ
    public static readonly string[] All = { Essay, Quiz };

    // lấy tên tiếng Việt của loại bài tập để hiển thị
    public static string Label(string? type) => string.Equals(type, Quiz, StringComparison.OrdinalIgnoreCase) ? "Trắc nghiệm" : "Tự luận";

    // kiểm tra bài tập có phải trắc nghiệm không
    public static bool IsQuiz(string? type) => string.Equals(type, Quiz, StringComparison.OrdinalIgnoreCase);
}
