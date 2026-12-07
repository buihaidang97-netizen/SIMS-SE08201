using SIMS.SimsDB.Entities;

namespace SIMS.Models;

public class UserListViewModel
{
    public List<User> Users { get; set; } = new();
    public List<MajorListItemDto> Majors { get; set; } = new();
    public string? Query { get; set; }
    public string? Role { get; set; }
    public string? Status { get; set; }
    public int? MajorId { get; set; }
    public int PendingCount { get; set; }
    public bool HasFilter =>
        !string.IsNullOrWhiteSpace(Query)
        || !string.IsNullOrWhiteSpace(Role)
        || !string.IsNullOrWhiteSpace(Status)
        || MajorId.HasValue;
}

