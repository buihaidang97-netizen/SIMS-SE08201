using Microsoft.EntityFrameworkCore;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers;

namespace SIMS.Tests.Unit.Users;

/// <summary>Admin đặt lại mật khẩu khi sửa tài khoản: có mật khẩu mới thì thay hash, để trống thì giữ nguyên.</summary>
public sealed class UserPasswordResetTests : IDisposable
{
    private readonly InMemoryTestDatabase _database = new();
    private readonly SimsDbContext _db;
    private readonly UserService _service;

    public UserPasswordResetTests()
    {
        _db = _database.CreateContext();
        _service = new UserService(new UserRepository(_db));
    }

    [Fact]
    public async Task Update_WithNewPassword_ReplacesHash_BlankPasswordKeepsOldHash()
    {
        var user = new User { Email = "reset@sims.edu", FullName = "Reset", Role = Roles.Teacher };
        await _service.CreateAsync(user, "oldpass1");

        await _service.UpdateAsync(user, "   ");
        var afterBlank = (await _db.Users.AsNoTracking().SingleAsync()).HashPassword;
        Assert.True(BCrypt.Net.BCrypt.Verify("oldpass1", afterBlank));

        await _service.UpdateAsync(user, "newpass2");
        var afterReset = (await _db.Users.AsNoTracking().SingleAsync()).HashPassword;
        Assert.True(BCrypt.Net.BCrypt.Verify("newpass2", afterReset));
        Assert.False(BCrypt.Net.BCrypt.Verify("oldpass1", afterReset));
    }

    public void Dispose()
    {
        _db.Dispose();
        _database.Dispose();
    }
}
