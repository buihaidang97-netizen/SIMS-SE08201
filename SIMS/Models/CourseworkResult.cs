namespace SIMS.Models;

// ============================================================================
// [KẾT QUẢ TRẢ VỀ CỦA SERVICE]  - mẫu "Result object": Service trả kết quả thay vì ném exception cho lỗi nghiệp vụ.
// Controller đọc Code để quyết định: Success -> banner xanh; NotFound -> 404; Forbidden -> 403; Invalid/Closed -> banner đỏ.
// Các hàm tạo nhanh: Ok, Warn (thành công kèm cảnh báo), NotFound, Forbidden, Invalid (dữ liệu sai), Closed (hết hạn/đã nộp/đã chấm).
// ============================================================================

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
