using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers;

namespace SIMS.Tests.Unit;

public sealed class InMemoryTestDatabaseTests
{
    [Fact]
    public async Task SeparateScenarios_AllowSameKeys_AndCleanupDoesNotAffectEachOther()
    {
        using var first = new InMemoryTestDatabase();
        using var second = new InMemoryTestDatabase();
        using (var write = first.CreateContext())
        {
            write.Users.Add(new User { UserId = 1, Email = "first@test.invalid", FullName = "First scenario" });
            await write.SaveChangesAsync();
        }
        using (var write = second.CreateContext())
        {
            Assert.Empty(await write.Users.ToListAsync());
            write.Users.Add(new User { UserId = 1, Email = "second@test.invalid", FullName = "Second scenario" });
            await write.SaveChangesAsync();
        }
        first.Dispose();
        using var read = second.CreateContext();
        Assert.Equal("second@test.invalid", (await read.Users.SingleAsync()).Email);
        Assert.Equal("Microsoft.EntityFrameworkCore.InMemory", read.Database.ProviderName);
    }

    [Fact]
    public async Task SameScenario_PersistsAcrossFreshContexts_WithoutSharingTrackedEntities()
    {
        await using var database = new InMemoryTestDatabase();
        await using var first = database.CreateContext();
        var user = new User { Email = "shared@test.invalid", FullName = "Before" };
        first.Users.Add(user);
        await first.SaveChangesAsync();
        await using (var second = database.CreateContext())
        {
            var loaded = await second.Users.SingleAsync();
            Assert.NotSame(user, loaded);
            loaded.FullName = "After";
            await second.SaveChangesAsync();
        }
        Assert.Equal("Before", user.FullName); // Context cũ vẫn giữ snapshot tracking riêng.
        await using var third = database.CreateContext();
        Assert.Equal("After", (await third.Users.SingleAsync()).FullName);
    }
}
