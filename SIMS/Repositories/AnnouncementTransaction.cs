using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using SIMS.Interfaces;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;
namespace SIMS.Repositories;

internal sealed class AnnouncementTransaction(SimsDbContext db, IDbContextTransaction transaction) : IAnnouncementTransaction
{
    private bool _committed;
    public async Task CommitAsync(CancellationToken cancellationToken) { await transaction.CommitAsync(cancellationToken); _committed = true; }
    public async ValueTask DisposeAsync()
    {
        try
        {
            if (!_committed)
            {
                await transaction.RollbackAsync(CancellationToken.None);
                foreach (var entry in db.ChangeTracker.Entries().Where(item => item.Entity is Announcement or AnnouncementRecipient).ToArray())
                    entry.State = EntityState.Detached;
            }
        }
        finally { await transaction.DisposeAsync(); }
    }
}
