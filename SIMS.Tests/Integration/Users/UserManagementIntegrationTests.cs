using System.Net;
using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers.Hieu;

namespace SIMS.Tests.Integration.Users;

/// <summary>
/// Điểm nối HTTP → UsersController → UserService → UserRepository → SQL Server thật:
/// Admin tạo tài khoản (mật khẩu lưu dạng băm), khóa tài khoản, và người bị khóa không vào được hệ thống.
/// </summary>
[Trait("Category", "SqlServer")]
public sealed class UserManagementIntegrationTests : IClassFixture<HieuWebAppFactory>
{
    private readonly HieuWebAppFactory _factory;

    public UserManagementIntegrationTests(HieuWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task AdminCreatesAndLocksUser_StoredInSql_AndLockedUserIsSentToAccountStatus()
    {
        var tag = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var email = $"it{tag.ToLowerInvariant()}@sims.edu";
        var admin = await HieuAdminClient.LoginAsync(_factory);
        int majorId;
        await using (var db = _factory.CreateDbContext())
            majorId = (await db.Majors.FirstAsync()).MajorId;

        // Tạo tài khoản qua form thật.
        var created = await admin.PostFormAsync("/Users/Create", "/Users/Create", new Dictionary<string, string>
        {
            ["FullName"] = "Sinh viên tích hợp " + tag,
            ["Email"] = email,
            ["Role"] = Roles.Student,
            ["StudentCode"] = "I" + tag,
            ["MajorId"] = majorId.ToString(),
            ["Password"] = HieuAdminClient.SeedPassword
        });
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        Assert.Equal("/Users", created.Headers.Location?.OriginalString);

        int userId;
        await using (var db = _factory.CreateDbContext())
        {
            var user = await db.Users.SingleAsync(u => u.Email == email);
            userId = user.UserId;
            Assert.Equal((UserStatuses.Active, Roles.Student, "I" + tag), (user.Status, user.Role, user.StudentCode));
            Assert.NotEqual(HieuAdminClient.SeedPassword, user.HashPassword);
            Assert.True(BCrypt.Net.BCrypt.Verify(HieuAdminClient.SeedPassword, user.HashPassword));
        }

        // Khóa tài khoản từ danh sách người dùng.
        var locked = await admin.PostFormAsync("/Users", $"/Users/SetStatus/{userId}?status={UserStatuses.Inactive}", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, locked.StatusCode);
        Assert.Contains("Đã khóa tài khoản.", await admin.GetHtmlAsync("/Users"));
        await using (var db = _factory.CreateDbContext())
            Assert.Equal(UserStatuses.Inactive, (await db.Users.SingleAsync(u => u.UserId == userId)).Status);

        // Người bị khóa đăng nhập đúng mật khẩu vẫn chỉ được đưa tới trang trạng thái tài khoản.
        var http = HieuAdminClient.CreateAnonymous(_factory);
        var login = await http.PostAsync("/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Login.Email"] = email,
            ["Login.Password"] = HieuAdminClient.SeedPassword,
            ["__RequestVerificationToken"] = await HieuAdminClient.GetTokenAsync(http, "/Login")
        }));
        Assert.Equal(HttpStatusCode.Redirect, login.StatusCode);
        Assert.Contains("/Login/AccountStatus", login.Headers.Location?.OriginalString);
    }
}
