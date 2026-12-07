namespace SIMS.Models;

public sealed record AnnouncementSentPageDto(IReadOnlyList<AnnouncementSentDto> Items, int TotalCount, int Page);
