using SIMS.Models;
using SIMS.SimsDB.Entities;
namespace SIMS.Interfaces;

public interface IAnnouncementRepository
{
    Task<IAnnouncementTransaction> BeginAsync(CancellationToken cancellationToken);
    Task<AnnouncementActorDto?> GetActorAsync(int actor, CancellationToken cancellationToken);
    Task<IReadOnlyList<AnnouncementOptionDto>> GetClassesAsync(int? teacher, CancellationToken cancellationToken);
    Task<IReadOnlyList<AnnouncementOptionDto>> GetMajorsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<NotificationRecipientCandidateDto>> GetCandidatesAsync(string audience, int? target, CancellationToken cancellationToken);
    Task<Announcement?> FindAsync(Guid id, CancellationToken cancellationToken);
    Task AddAsync(Announcement announcement, IReadOnlyList<int> studentIds, CancellationToken cancellationToken);
    Task DeleteAsync(Guid id, DateTimeOffset now, CancellationToken cancellationToken);
    Task<AnnouncementSentPageDto> GetSentAsync(int actor, int page, string search, string audience, CancellationToken cancellationToken);
}
