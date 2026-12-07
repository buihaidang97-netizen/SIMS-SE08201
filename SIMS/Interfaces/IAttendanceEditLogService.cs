using SIMS.Models;

namespace SIMS.Interfaces;

public interface IAttendanceEditLogService
{
    /// <summary>Các lần GV sửa phiếu điểm danh đã lưu, mới nhất trước (tối đa 200), lọc theo từ khóa.</summary>
    Task<AttendanceEditLogViewModel> GetRecentAsync(string? search);
}
