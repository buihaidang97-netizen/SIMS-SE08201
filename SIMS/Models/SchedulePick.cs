namespace SIMS.Models;

// Một ô được chọn trên thời khóa biểu: học vào Thứ (Day) ở Ca (SlotNumber) mỗi tuần.
public class SchedulePick
{
    public DayOfWeek Day { get; set; }
    public int SlotNumber { get; set; }
}
