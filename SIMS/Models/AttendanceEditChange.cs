namespace SIMS.Models;

/// <summary>Thay đổi điểm danh của 1 sinh viên trong một lần sửa phiếu (Status null = trước đó chưa có).</summary>
public sealed record AttendanceEditChange(int StudentId, string? StudentCode, string FullName,
    string? OldStatus, string NewStatus, string? OldNote, string? NewNote);
