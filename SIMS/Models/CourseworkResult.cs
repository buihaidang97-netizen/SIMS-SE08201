namespace SIMS.Models;

/// <summary>
/// Service trả kết quả thay vì ném lỗi; Message là câu tiếng Việt hiển thị được cho người dùng.
/// IsWarning: thao tác chính đã thành công nhưng có phần phụ cần báo (vd. chưa gửi được thông báo).
/// </summary>
public sealed record CourseworkResult(CourseworkResultCode Code, string? Message = null, int? Id = null, bool IsWarning = false)
{
    public bool Succeeded => Code == CourseworkResultCode.Success;

    public static CourseworkResult Ok(int? id = null, string? message = null) => new(CourseworkResultCode.Success, message, id);
    public static CourseworkResult Warn(int? id, string message) => new(CourseworkResultCode.Success, message, id, true);
    public static CourseworkResult NotFound(string message = "Không tìm thấy dữ liệu.") => new(CourseworkResultCode.NotFound, message);
    public static CourseworkResult Forbidden(string message = "Bạn không có quyền thực hiện thao tác này.") => new(CourseworkResultCode.Forbidden, message);
    public static CourseworkResult Invalid(string message) => new(CourseworkResultCode.Invalid, message);
    public static CourseworkResult Closed(string message) => new(CourseworkResultCode.Closed, message);
}
