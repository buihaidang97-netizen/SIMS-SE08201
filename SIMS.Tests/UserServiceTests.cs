using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;
using Xunit;

namespace SIMS.Tests;

public class UserServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly SimsDbContext _db;
    private readonly UserService _service;

    public UserServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _db = new SimsDbContext(new DbContextOptionsBuilder<SimsDbContext>()
            .UseSqlite(_connection).Options);
        _db.Database.EnsureCreated();
        _service = new UserService(new UserRepository(_db));
    }

    [Fact]
    public async Task Login_WithCorrectPassword_ReturnsUser()
    {
        await _service.CreateAsync(new User { Email = "an@sims.edu", FullName = "Le Van An", Role = Roles.Student }, "secret123");

        var user = await _service.LoginAsync("an@sims.edu", "secret123");

        Assert.NotNull(user);
        Assert.Equal("Le Van An", user!.FullName);
    }

    [Fact]
    public async Task Login_WithWrongPassword_ReturnsNull()
    {
        await _service.CreateAsync(new User { Email = "an@sims.edu", FullName = "Le Van An" }, "secret123");

        Assert.Null(await _service.LoginAsync("an@sims.edu", "wrong-password"));
    }

    [Fact]
    public async Task Login_UnknownEmail_ReturnsNull()
    {
        Assert.Null(await _service.LoginAsync("nobody@sims.edu", "secret123"));
    }

    [Fact]
    public async Task Create_DuplicateEmail_Throws()
    {
        await _service.CreateAsync(new User { Email = "an@sims.edu", FullName = "Le Van An" }, "secret123");

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => _service.CreateAsync(new User { Email = "an@sims.edu", FullName = "Nguyen Van B" }, "secret123"));
    }

    [Fact]
    public async Task Create_StoresHashedPassword()
    {
        await _service.CreateAsync(new User { Email = "an@sims.edu", FullName = "Le Van An" }, "secret123");

        var stored = await _db.Users.SingleAsync();
        Assert.NotEqual("secret123", stored.HashPassword);
        Assert.True(BCrypt.Net.BCrypt.Verify("secret123", stored.HashPassword));
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }
}
