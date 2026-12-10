using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB;

namespace SIMS.Repositories;

/// <summary>
/// Chạy một nhóm thao tác trong một giao dịch. SQL Server: bọc giao dịch để dữ liệu liên quan luôn khớp nhau.
/// InMemory (unit test) không hỗ trợ giao dịch nên chạy thẳng.
/// </summary>
internal static class DbTransaction
{
    public static async Task RunAsync(SimsDbContext db, Func<Task> work)
    {
        if (!db.Database.IsRelational())
        {
            await work();
            return;
        }

        await using var transaction = await db.Database.BeginTransactionAsync();
        await work();
        await transaction.CommitAsync();
    }
}
