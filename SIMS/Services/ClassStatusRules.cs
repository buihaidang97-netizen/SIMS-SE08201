namespace SIMS.Services;

/// <summary>
/// Trạng thái lớp tự tính theo ngày: trước ngày bắt đầu = Chưa mở, trong khoảng = Đang học,
/// sau buổi cuối = Đã đóng. Không cần người dùng chọn hay tác vụ chạy ngầm.
/// </summary>
public static class ClassStatusRules
{
    public const int NotStarted = 0;
    public const int Ongoing = 1;
    public const int Closed = 2;
    public const int DefaultCapacity = 40;

    /// <summary>Lớp thiếu ngày (dữ liệu cũ) thì giữ trạng thái đang lưu.</summary>
    public static int Compute(DateTime? startDate, DateTime? endDate, DateTime today, int storedStatus)
    {
        if (startDate == null || endDate == null)
            return storedStatus;
        if (today.Date < startDate.Value.Date)
            return NotStarted;
        return today.Date > endDate.Value.Date ? Closed : Ongoing;
    }

    /// <summary>Học kỳ suy ra từ ngày bắt đầu: tháng 1–6 → "năm.1", tháng 7–12 → "năm.2".</summary>
    public static string SemesterOf(DateTime startDate) => $"{startDate.Year}.{(startDate.Month <= 6 ? 1 : 2)}";
}
