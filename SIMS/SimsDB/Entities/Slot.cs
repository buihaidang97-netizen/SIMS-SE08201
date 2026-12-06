namespace SIMS.SimsDB.Entities;

// Ca học cố định trong ngày (1..6).
public class Slot
{
    public int SlotId { get; set; }
    public int SlotNumber { get; set; }
    public TimeOnly StartTime { get; set; }
    public TimeOnly EndTime { get; set; }
    public string Label { get; set; } = "";
}
