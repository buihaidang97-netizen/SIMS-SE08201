using SIMS.Models;

namespace SIMS.Services;

/// <summary>
/// Sinh danh sách buổi học từ các ô Thứ + Ca đã chọn trên thời khóa biểu.
/// Hàm thuần (không DB) để test dễ; JS phía trình duyệt dùng cùng thuật toán chỉ để xem trước.
/// </summary>
public static class ClassScheduleGenerator
{
    public const int MaxSessions = 200;
    public const int MinSlot = 1;
    public const int MaxSlot = 6;

    /// <summary>Kiểm tra dữ liệu lịch: có ô, ca 1–6, không trùng ô, số buổi 1–200.</summary>
    public static bool IsValid(IReadOnlyCollection<SchedulePick> picks, int totalSessions) =>
        totalSessions is >= 1 and <= MaxSessions
        && picks.Count > 0
        && picks.All(p => p.SlotNumber is >= MinSlot and <= MaxSlot && Enum.IsDefined(p.Day))
        && picks.Select(p => (p.Day, p.SlotNumber)).Distinct().Count() == picks.Count;

    /// <summary>
    /// Đi từng ngày kể từ ngày bắt đầu; ngày nào có ô được chọn thì thêm buổi theo thứ tự ca tăng dần,
    /// tới khi đủ tổng số buổi. Vd 15 buổi + 2 ô/tuần → 7 tuần rưỡi (tuần cuối 1 buổi).
    /// </summary>
    public static IReadOnlyList<PlannedSession> Generate(DateTime startDate, IReadOnlyCollection<SchedulePick> picks, int totalSessions)
    {
        if (!IsValid(picks, totalSessions))
            throw new ArgumentException("Lịch học không hợp lệ.", nameof(picks));

        var byDay = picks.GroupBy(p => p.Day)
            .ToDictionary(g => g.Key, g => g.Select(p => p.SlotNumber).Order().ToArray());

        var sessions = new List<PlannedSession>(totalSessions);
        for (var date = startDate.Date; sessions.Count < totalSessions; date = date.AddDays(1))
        {
            if (!byDay.TryGetValue(date.DayOfWeek, out var slots))
                continue;

            foreach (var slot in slots)
            {
                sessions.Add(new PlannedSession(date, slot));
                if (sessions.Count == totalSessions)
                    break;
            }
        }
        return sessions;
    }
}
