namespace SIMS.Models;

public sealed record AnnouncementSentDto(Guid Id, string Title, string Body, string AudienceLabel,
    DateTimeOffset CreatedAt, int RecipientCount, int ReadCount);
