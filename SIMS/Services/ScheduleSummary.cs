namespace SIMS.Services;

/// <summary>
/// Tóm tắt lịch học của lớp, vd "Thứ 2 · Ca 6, Thứ 5 · Ca 6". Chỉ lấy các cặp Thứ + Ca lặp lại hằng tuần
/// (bỏ buổi lẻ do đổi lịch); lớp chỉ có buổi lẻ thì liệt kê hết. Sắp theo Thứ 2 → CN rồi theo ca.
/// </summary>
public static class ScheduleSummary
{
    private static readonly string[] DayNames = ["CN", "Thứ 2", "Thứ 3", "Thứ 4", "Thứ 5", "Thứ 6", "Thứ 7"];

    public static string DayName(DayOfWeek day) => DayNames[(int)day];

    public static string Describe(IEnumerable<(DateTime Date, int? SlotNumber)> sessions)
    {
        var pairs = sessions
            .Where(s => s.SlotNumber != null)
            .GroupBy(s => (Day: ((int)s.Date.DayOfWeek + 6) % 7, Slot: s.SlotNumber!.Value)) // Thứ 2 = 0 … CN = 6
            .ToList();
        var weekly = pairs.Where(g => g.Count() > 1).ToList();
        return string.Join(", ", (weekly.Count > 0 ? weekly : pairs)
            .OrderBy(g => g.Key.Day).ThenBy(g => g.Key.Slot)
            .Select(g => $"{DayNames[(g.Key.Day + 1) % 7]} · Ca {g.Key.Slot}"));
    }
}
