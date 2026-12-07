namespace SIMS.Models;

public sealed class StudentScheduleViewModel
{
    public DateOnly Week { get; init; }
    public DateOnly Today { get; init; }
    public IReadOnlyList<StudentSessionDto> Rows { get; init; } = [];
    public IReadOnlyList<DateOnly> AvailableWeeks { get; init; } = [];
    public IReadOnlyList<StudentScheduleSlotDto> ConfiguredSlots { get; init; } = [];
    public bool CanPrevious => Week.Year > 1 || Week.DayOfYear > 7;
    public bool CanNext => Week < new DateOnly(9999, 12, 20);
    public DateOnly End => Week.AddDays(6);
    public IReadOnlyList<(int Number, string Label)> Slots => Enumerable.Range(1, 6).Select(number =>
    {
        // Session snapshots can retain different times after the slot configuration changes.
        var times = Rows.Where(session => session.SlotNumber == number
                && session.StartTime is { } start && session.EndTime is { } end && end > start)
            .Select(session => $"{session.StartTime:HH:mm} – {session.EndTime:HH:mm}").Distinct().ToArray();
        var label = times.Length switch
        {
            1 => times[0],
            > 1 => "Giờ theo từng buổi",
            _ => ConfiguredSlots.FirstOrDefault(slot => slot.Number == number)?.Label ?? "Chưa có giờ học"
        };
        return (Number: number, Label: label);
    }).ToArray();
}
