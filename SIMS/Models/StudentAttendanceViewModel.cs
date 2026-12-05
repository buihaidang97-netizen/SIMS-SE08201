namespace SIMS.Models;

public sealed class StudentAttendanceViewModel
{
    public int? ClassId { get; init; }
    public string Search { get; init; } = "";
    public IReadOnlyList<StudentSessionDto> Classes { get; init; } = [];
    public IReadOnlyList<StudentSessionDto> Rows { get; init; } = [];
    public int Present => Rows.Count(item => item.Status == "P");
    public int Late => Rows.Count(item => item.Status == "L");
    public int Absent => Rows.Count(item => item.Status == "A");
    public int PresentRate => Rows.Count == 0 ? 0 : (int)Math.Round(Present * 100d / Rows.Count);
    public static DateOnly WeekStart(DateOnly day) => day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
}
