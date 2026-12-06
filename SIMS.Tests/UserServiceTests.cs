using Microsoft.EntityFrameworkCore;
using SIMS.Repositories;
using SIMS.Services;
using SIMS.SimsDB;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers;
using Xunit;

namespace SIMS.Tests;

public class UserServiceTests : IDisposable
{
    private readonly InMemoryTestDatabase _database = new();
    private readonly SimsDbContext _db;
    private readonly UserService _service;

    public UserServiceTests()
    {
        _db = _database.CreateContext();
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

    [Fact]
    public async Task Delete_RemovesUser()
    {
        await _service.CreateAsync(new User { Email = "an@sims.edu", FullName = "Le Van An" }, "secret123");
        var id = (await _db.Users.SingleAsync()).UserId;

        await _service.DeleteAsync(id);

        Assert.Null(await _service.GetByIdAsync(id));
    }

    [Fact]
    public async Task ChangePassword_WithCorrectCurrent_UpdatesHash()
    {
        await _service.CreateAsync(new User { Email = "an@sims.edu", FullName = "Le Van An" }, "secret123");
        var id = (await _db.Users.SingleAsync()).UserId;

        var ok = await _service.ChangePasswordAsync(id, "secret123", "newpass456");

        Assert.True(ok);
        Assert.NotNull(await _service.LoginAsync("an@sims.edu", "newpass456"));
        Assert.Null(await _service.LoginAsync("an@sims.edu", "secret123"));
    }

    [Fact]
    public async Task ChangePassword_WithWrongCurrent_Fails()
    {
        await _service.CreateAsync(new User { Email = "an@sims.edu", FullName = "Le Van An" }, "secret123");
        var id = (await _db.Users.SingleAsync()).UserId;

        var ok = await _service.ChangePasswordAsync(id, "wrong", "newpass456");

        Assert.False(ok);
        Assert.NotNull(await _service.LoginAsync("an@sims.edu", "secret123"));
    }

    [Fact]
    public async Task ProvisionExternal_NewEmail_CreatesStudent()
    {
        var user = await _service.ProvisionExternalAsync("google@sims.edu", "Google User");

        Assert.Equal(Roles.Student, user.Role);
        Assert.Equal(UserStatuses.Inactive, user.Status);
        Assert.Equal("Google User", user.FullName);
        Assert.NotNull(await _service.GetByEmailAsync("google@sims.edu"));
    }

    [Fact]
    public async Task ProvisionExternal_BlankName_FallsBackToEmail()
    {
        var user = await _service.ProvisionExternalAsync("google@sims.edu", "");

        Assert.Equal("google@sims.edu", user.FullName);
    }

    [Fact]
    public async Task ProvisionExternal_ExistingEmail_ReturnsSameUser_NoDuplicate()
    {
        await _service.CreateAsync(new User { Email = "an@sims.edu", FullName = "Le Van An" }, "secret123");

        var provisioned = await _service.ProvisionExternalAsync("an@sims.edu", "Khac Ten");

        Assert.Equal("Le Van An", provisioned.FullName);
        Assert.Equal(1, await _db.Users.CountAsync());
    }

    [Fact]
    public async Task IsProfileComplete_NewGoogleUser_ReturnsFalse()
    {
        var user = await _service.ProvisionExternalAsync("newgoogle@sims.edu", "Google Student");

        Assert.False(_service.IsProfileComplete(user));
    }

    [Fact]
    public void IsProfileComplete_FullStudentInfo_ReturnsTrue()
    {
        var user = new User
        {
            Email = "newgoogle@sims.edu",
            FullName = "Nguyen Van A",
            Phone = "0912345678",
            Address = "Ha Noi",
            DateOfBirth = new DateTime(2005, 1, 1),
            Gender = 1,
            StudentCode = "BH00123",
            Role = Roles.Student
        };

        Assert.True(_service.IsProfileComplete(user));
    }

    [Fact]
    public async Task ToggleStatus_SwitchesBetweenInactiveAndActive()
    {
        var user = await _service.ProvisionExternalAsync("pending@sims.edu", "Pending Student");
        Assert.Equal(UserStatuses.Inactive, user.Status);

        Assert.True(await _service.ToggleStatusAsync(user.UserId));
        Assert.Equal(UserStatuses.Active, (await _service.GetByIdAsync(user.UserId))!.Status);

        Assert.True(await _service.ToggleStatusAsync(user.UserId));
        Assert.Equal(UserStatuses.Inactive, (await _service.GetByIdAsync(user.UserId))!.Status);

        Assert.True(await _service.SetStatusAsync(user.UserId, UserStatuses.Rejected));
        Assert.Equal(UserStatuses.Rejected, (await _service.GetByIdAsync(user.UserId))!.Status);
    }

    [Fact]
    public async Task Update_DuplicateEmailOrStudentCode_Throws()
    {
        var u1 = new User { Email = "u1@sims.edu", FullName = "U1", Role = Roles.Student, StudentCode = "BH02199" };
        var u2 = new User { Email = "u2@sims.edu", FullName = "U2", Role = Roles.Student, StudentCode = "BH02200" };
        await _service.CreateAsync(u1, "secret123");
        await _service.CreateAsync(u2, "secret123");

        u2.StudentCode = "bh02199";
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(u2, null));

        u2.StudentCode = "BH02200";
        u2.Email = "u1@sims.edu";
        await Assert.ThrowsAsync<InvalidOperationException>(() => _service.UpdateAsync(u2, null));
    }

    [Fact]
    public async Task Create_NonStudent_ClearsStudentCode()
    {
        var teacher = new User { Email = "gv@sims.edu", FullName = "GV", Role = Roles.Teacher, StudentCode = "BH99999" };
        await _service.CreateAsync(teacher, "secret123");

        var saved = await _service.GetByEmailAsync("gv@sims.edu");
        Assert.Null(saved!.StudentCode);
    }

    [Fact]
    public async Task Search_FiltersByQueryRoleStatusAndMajor()
    {
        var m1 = new Major { Code = "CNTT", Name = "Cong nghe thong tin" };
        _db.Majors.Add(m1);
        await _db.SaveChangesAsync();

        await _service.CreateAsync(new User { Email = "an@sims.edu", FullName = "Le Van An", Role = Roles.Student, StudentCode = "BH00001", Status = UserStatuses.Active, MajorId = m1.MajorId }, "123456");
        await _service.CreateAsync(new User { Email = "binh@sims.edu", FullName = "Pham Thi Binh", Role = Roles.Student, StudentCode = "BH00002", Status = UserStatuses.Inactive, MajorId = m1.MajorId }, "123456");
        await _service.CreateAsync(new User { Email = "gv@sims.edu", FullName = "GV Tran", Role = Roles.Teacher, Status = UserStatuses.Active }, "123456");

        var byCode = await _service.SearchAsync("BH00002", null, null, null);
        Assert.Single(byCode);
        Assert.Equal("binh@sims.edu", byCode[0].Email);

        var byFilter = await _service.SearchAsync(null, Roles.Student, UserStatuses.Inactive, m1.MajorId);
        Assert.Single(byFilter);
        Assert.Equal("binh@sims.edu", byFilter[0].Email);
    }

    public void Dispose()
    {
        _db.Dispose();
        _database.Dispose();
    }
}
