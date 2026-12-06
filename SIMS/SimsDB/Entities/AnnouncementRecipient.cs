namespace SIMS.SimsDB.Entities;

public sealed class AnnouncementRecipient
{
    public Guid AnnouncementId { get; set; }
    public int StudentId { get; set; }
    public DateTimeOffset? ReadAt { get; set; }
}
