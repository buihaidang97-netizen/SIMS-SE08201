namespace SIMS.Models;

public sealed record StudentScheduleSlotDto(int Number, TimeOnly StartTime, TimeOnly EndTime)
{
    public string Label => $"{StartTime:HH:mm} – {EndTime:HH:mm}";
}
