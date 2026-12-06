namespace SIMS.SimsDB.Entities;

public sealed class Announcement
{
    public Guid AnnouncementId { get; set; }
    public int SenderId { get; set; }
    public string SenderName { get; set; } = "";
    public string Title { get; set; } = "";
    public string Body { get; set; } = "";
    public string Audience { get; set; } = "";
    public string AudienceLabel { get; set; } = "";
    public int? ClassId { get; set; }
    public int? MajorId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}
