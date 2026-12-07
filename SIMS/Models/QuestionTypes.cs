namespace SIMS.Models;

/// <summary>Giá trị lưu ở Question.QuestionType (theo LMS): mcq và code_reading chọn A–D, fill_blank nhập chữ.</summary>
public static class QuestionTypes
{
    public const string MultipleChoice = "mcq";
    public const string CodeReading = "code_reading";
    public const string FillBlank = "fill_blank";

    public static readonly string[] All = { MultipleChoice, CodeReading, FillBlank };

    public static readonly string[] OptionKeys = { "A", "B", "C", "D" };

    public static bool IsFillBlank(string? type) => string.Equals(type, FillBlank, StringComparison.Ordinal);

    public static string Label(string? type) => type switch
    {
        CodeReading => "Đọc hiểu code",
        FillBlank => "Điền khuyết",
        _ => "Trắc nghiệm"
    };
}
