namespace SIMS.Models;

// [MÃ KẾT QUẢ NGHIỆP VỤ] dùng trong CourseworkResult.

/// <summary>Kết quả nghiệp vụ của module bài tập / nộp bài / chấm điểm / học liệu.</summary>
public enum CourseworkResultCode
{
    // Thành công.
    Success,
    // Không tìm thấy -> HTTP 404.
    NotFound,
    // Không có quyền -> HTTP 403.
    Forbidden,
    // Dữ liệu không hợp lệ -> banner lỗi.
    Invalid,
    // Đã đóng: hết hạn / đã nộp / đã chấm -> banner lỗi.
    Closed
}
