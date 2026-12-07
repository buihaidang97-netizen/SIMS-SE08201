namespace SIMS.Models;

public sealed class AnnouncementsViewModel
{
    public bool IsAdmin { get; init; }
    public AnnouncementFormViewModel Form { get; set; } = new();
    public IReadOnlyList<AnnouncementOptionDto> Classes { get; init; } = [];
    public IReadOnlyList<AnnouncementOptionDto> Majors { get; init; } = [];
    public IReadOnlyList<AnnouncementSentDto> Sent { get; init; } = [];
    public int Page { get; init; } = 1;
    public bool HasNext { get; init; }
    public string Search { get; init; } = "";
    public string Audience { get; init; } = "";
    public int TotalCount { get; init; }
}
