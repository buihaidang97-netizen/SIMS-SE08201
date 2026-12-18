// khai báo namespace model
namespace SIMS.Models;

// các loại câu hỏi trắc nghiệm
public static class QuestionTypes
{
    // loại chọn đáp án A-D
    public const string MultipleChoice = "mcq";
    // loại đọc hiểu code rồi chọn A-D
    public const string CodeReading = "code_reading";
    // loại điền khuyết
    public const string FillBlank = "fill_blank";

    // danh sách các loại câu hỏi hợp lệ
    public static readonly string[] All = { MultipleChoice, CodeReading, FillBlank };

    // các chữ cái phương án hợp lệ
    public static readonly string[] OptionKeys = { "A", "B", "C", "D" };

    // kiểm tra câu hỏi có phải điền khuyết không
    public static bool IsFillBlank(string? type) => string.Equals(type, FillBlank, StringComparison.Ordinal);

    // lấy tên tiếng Việt của loại câu hỏi để hiển thị
    public static string Label(string? type) => type switch
    {
        // tên loại đọc hiểu code
        CodeReading => "Đọc hiểu code",
        // tên loại điền khuyết
        FillBlank => "Điền khuyết",
        // tên mặc định là trắc nghiệm
        _ => "Trắc nghiệm"
    };
}
