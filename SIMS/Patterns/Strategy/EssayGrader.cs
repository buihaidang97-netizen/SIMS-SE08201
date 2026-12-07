using SIMS.Models;

namespace SIMS.Patterns.Strategy;

/// <summary>Chấm tự luận: điểm do giảng viên nhập, chỉ kiểm tra nằm trong thang 0..MaxScore.</summary>
public sealed class EssayGrader : IAssignmentGrader
{
    public string AssignmentType => AssignmentTypes.Essay;

    public GradeOutcome Grade(GradingInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (input.ManualScore is not { } score || double.IsNaN(score))
            throw new ArgumentException("Bài tự luận cần giảng viên nhập điểm.", nameof(input));
        if (score < 0 || score > input.MaxScore)
            throw new ArgumentOutOfRangeException(nameof(input), $"Điểm phải từ 0 đến {input.MaxScore:0.##}.");

        return new GradeOutcome(Math.Round(score, 2, MidpointRounding.AwayFromZero));
    }
}
