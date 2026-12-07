namespace SIMS.Models;

/// <summary>Trang Admin "Nhật ký sửa điểm danh": các lần sửa mới nhất (tối đa Limit) theo từ khóa.</summary>
public sealed record AttendanceEditLogViewModel(IReadOnlyList<AttendanceEditLogRow> Rows, string? Search, int Limit);
