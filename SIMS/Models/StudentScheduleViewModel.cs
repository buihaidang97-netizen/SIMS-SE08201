namespace SIMS.Models;

public sealed class StudentScheduleViewModel
{
    public DateOnly Week { get; init; }
    public DateOnly Today { get; init; }
    public IReadOnlyList<StudentSessionDto> Rows { get; init; } = [];
    public IReadOnlyList<DateOnly> AvailableWeeks { get; init; } = [];
    public bool CanPrevious => Week.Year > 1 || Week.DayOfYear > 7;
    public bool CanNext => Week < new DateOnly(9999, 12, 20);
    public DateOnly End => Week.AddDays(6);
    public static readonly (int Number, string Label)[] Slots =
    [ (1,"07:15 – 09:15"), (2,"09:25 – 11:25"), (3,"12:00 – 14:00"),
      (4,"14:10 – 16:10"), (5,"16:20 – 18:20"), (6,"18:30 – 20:30") ];
}
