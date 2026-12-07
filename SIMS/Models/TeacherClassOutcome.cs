namespace SIMS.Models;

/// <summary>Kết quả kèm dữ liệu và thông báo cho người dùng (thành công hoặc lý do lỗi).</summary>
public sealed record TeacherClassOutcome<T>(TeacherClassResult Result, T? Data = default, string? Message = null)
{
    public static TeacherClassOutcome<T> Fail(TeacherClassResult result, string? message = null) => new(result, default, message);
}
