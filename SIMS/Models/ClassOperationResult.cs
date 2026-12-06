namespace SIMS.Models;

/// <summary>Kết quả mở/sửa lớp hoặc đổi lịch, kèm danh sách buổi bị trùng và các cờ phụ.</summary>
public sealed record ClassOperationResult(
    ClassResult Result,
    int? ClassId = null,
    IReadOnlyList<ScheduleConflictDto>? Conflicts = null,
    bool CapacityExceedsRoom = false,
    bool NotificationSent = false)
{
    public IReadOnlyList<ScheduleConflictDto> ConflictList => Conflicts ?? [];
    public static ClassOperationResult Fail(ClassResult result) => new(result);
}
