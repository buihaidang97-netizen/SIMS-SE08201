namespace SIMS.Models;

// Kết quả nghiệp vụ của trang Lớp phụ trách (Giảng viên).
public enum TeacherClassResult
{
    Success,
    NotFound,
    Forbidden,
    SessionLocked,
    AttendanceFailed
}
