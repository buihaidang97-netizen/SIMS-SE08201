using SIMS.Models;
namespace SIMS.Interfaces;

public interface IAnnouncementService
{
    Task<NotificationResult<AnnouncementsViewModel>> GetAsync(int actor, bool admin, int page = 1, CancellationToken cancellationToken = default);
    Task<NotificationResult<AnnouncementsViewModel>> GetAsync(int actor, bool admin, int page, string? search, string? audience, CancellationToken cancellationToken = default);
    Task<NotificationResult<int>> SendAsync(int actor, bool admin, AnnouncementFormViewModel form, CancellationToken cancellationToken = default);
    Task<NotificationResult<bool>> DeleteAsync(int actor, Guid id, CancellationToken cancellationToken = default);
}
