using System.Net;
using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers.Hieu;

namespace SIMS.Tests.Integration.Users;

/// <summary>
/// Điểm nối HTTP → ProfileController → UserService → SQL Server thật:
/// sinh viên cập nhật thông tin liên hệ (không sửa được họ tên) và đổi mật khẩu của chính mình.
/// </summary>
[Trait("Category", "SqlServer")]
public sealed class ProfileIntegrationTests : IClassFixture<HieuWebAppFactory>
{
    private readonly HieuWebAppFactory _factory;

    public ProfileIntegrationTests(HieuWebAppFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task StudentUpdatesContactInfoAndChangesPassword_SavedInSql_NameStaysLocked()
    {
        var tag = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        var email = $"pf{tag.ToLowerInvariant()}@sims.edu";
        HieuAdminClient.CreateAnonymous(_factory); // khởi động host để database test được tạo và seed
        int userId;
        await using (var db = _factory.CreateDbContext())
        {
            var user = new User
            {
                FullName = "Hồ sơ " + tag, Email = email, Role = Roles.Student, Status = UserStatuses.Active,
                StudentCode = "P" + tag, MajorId = (await db.Majors.FirstAsync()).MajorId,
                Phone = "0900000000", Address = "Hà Nội", DateOfBirth = new DateTime(2004, 1, 1), Gender = 1,
                HashPassword = BCrypt.Net.BCrypt.HashPassword(HieuAdminClient.SeedPassword), CreatedAt = DateTime.Now
            };
            db.Users.Add(user);
            await db.SaveChangesAsync();
            userId = user.UserId;
        }
        var student = await HieuAdminClient.LoginAsync(_factory, email);

        // Cập nhật thông tin liên hệ, thử đổi cả họ tên (sinh viên không được phép).
        var saved = await student.PostFormAsync("/Profile", "/Profile", new Dictionary<string, string>
        {
            ["FullName"] = "Tên bị đổi",
            ["Email"] = email,
            ["Phone"] = "0911222333",
            ["Address"] = "Đà Nẵng",
            ["DateOfBirth"] = "2004-01-01",
            ["Gender"] = "1"
        });
        Assert.Equal(HttpStatusCode.Redirect, saved.StatusCode);
        Assert.Contains("Đã lưu thông tin cá nhân.", await student.GetHtmlAsync("/Profile"));

        // Đổi mật khẩu.
        var changed = await student.PostFormAsync("/Profile/ChangePassword", "/Profile/ChangePassword", new Dictionary<string, string>
        {
            ["CurrentPassword"] = HieuAdminClient.SeedPassword,
            ["NewPassword"] = "MatKhauMoi@1",
            ["ConfirmPassword"] = "MatKhauMoi@1"
        });
        Assert.Equal(HttpStatusCode.Redirect, changed.StatusCode);

        await using (var db = _factory.CreateDbContext())
        {
            var user = await db.Users.SingleAsync(u => u.UserId == userId);
            Assert.Equal(("0911222333", "Đà Nẵng", "Hồ sơ " + tag), (user.Phone, user.Address, user.FullName));
            Assert.True(BCrypt.Net.BCrypt.Verify("MatKhauMoi@1", user.HashPassword));
            Assert.False(BCrypt.Net.BCrypt.Verify(HieuAdminClient.SeedPassword, user.HashPassword));
        }
    }
}
