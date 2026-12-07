using SIMS.Models;

namespace SIMS.Interfaces;

/// <summary>Nhật ký sửa điểm danh (HIẾU). AddAsync chạy trong giao dịch đang mở của AttendanceService.</summary>
public interface IAttendanceEditRepository
{
    Task AddAsync(AttendanceEditRecord record, CancellationToken cancellationToken = default);

    /// <summary>Mới nhất trước; lọc theo mã lớp / tên môn / tên hoặc email giảng viên.</summary>
    Task<List<AttendanceEditLogRow>> GetRecentAsync(string? search, int limit, CancellationToken cancellationToken = default);
}
