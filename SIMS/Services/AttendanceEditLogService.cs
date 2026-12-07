using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Services;

/// <summary>Trang Admin "Nhật ký sửa điểm danh" (HIẾU): chỉ đọc nhật ký do AttendanceService ghi.</summary>
public class AttendanceEditLogService : IAttendanceEditLogService
{
    public const int Limit = 200;
    private readonly IAttendanceEditRepository _repo;

    public AttendanceEditLogService(IAttendanceEditRepository repo)
    {
        _repo = repo;
    }

    public async Task<AttendanceEditLogViewModel> GetRecentAsync(string? search)
    {
        search = string.IsNullOrWhiteSpace(search) ? null : search.Trim();
        if (search?.Length > 100) search = search[..100];
        return new AttendanceEditLogViewModel(await _repo.GetRecentAsync(search, Limit), search, Limit);
    }
}
