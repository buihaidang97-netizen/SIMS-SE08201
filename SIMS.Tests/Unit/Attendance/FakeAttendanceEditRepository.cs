using SIMS.Exceptions;
using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Tests.Unit.Attendance;

/// <summary>Nhật ký sửa điểm danh trong RAM; Fail = giả lập lỗi ghi nhật ký.</summary>
internal sealed class FakeAttendanceEditRepository : IAttendanceEditRepository
{
    public List<AttendanceEditRecord> Added { get; } = [];
    public List<AttendanceEditLogRow> Rows { get; } = [];
    public bool Fail { get; set; }
    public (string? Search, int Limit)? LastQuery { get; private set; }

    public Task AddAsync(AttendanceEditRecord record, CancellationToken cancellationToken = default)
    {
        if (Fail) throw new AttendanceRepositoryException("Không ghi được nhật ký sửa điểm danh.");
        Added.Add(record);
        return Task.CompletedTask;
    }

    public Task<List<AttendanceEditLogRow>> GetRecentAsync(string? search, int limit, CancellationToken cancellationToken = default)
    {
        LastQuery = (search, limit);
        return Task.FromResult(Rows.ToList());
    }
}
