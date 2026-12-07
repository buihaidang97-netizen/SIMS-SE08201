using System.Net;
using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers.Hieu;

namespace SIMS.Tests.Integration.Majors;

/// <summary>
/// Điểm nối HTTP → MajorController → MajorService → MajorRepository → SQL Server thật
/// (DB riêng, có dữ liệu DbSeeder: ngành M01..M15 đã có môn và sinh viên).
/// </summary>
[Trait("Category", "SqlServer")]
public sealed class MajorIntegrationTests : IClassFixture<HieuWebAppFactory>
{
    private readonly HieuWebAppFactory _factory;

    public MajorIntegrationTests(HieuWebAppFactory factory)
    {
        _factory = factory;
    }

    private static string UniqueCode(string prefix) => prefix + Guid.NewGuid().ToString("N")[..6];

    [Fact]
    public async Task AdminCreatesMajor_StoredUppercaseInSql_AndListShowsDbCounts()
    {
        var admin = await HieuAdminClient.LoginAsync(_factory);
        var code = UniqueCode("it");

        var response = await admin.PostFormAsync("/Major/Create", "/Major/Create", new Dictionary<string, string>
        {
            ["Code"] = code,
            ["Name"] = "Ngành tích hợp",
            ["Description"] = "Tạo từ test"
        });

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Major", response.Headers.Location?.OriginalString);
        await using (var db = _factory.CreateDbContext())
        {
            var saved = await db.Majors.SingleAsync(m => m.Code == code.ToUpperInvariant());
            Assert.Equal("Ngành tích hợp", saved.Name);
        }

        // Danh sách đọc số môn/SV bằng truy vấn SQL thật: ngành M01 có dữ liệu seed.
        int m01Subjects, m01Students;
        await using (var db = _factory.CreateDbContext())
        {
            var m01 = await db.Majors.SingleAsync(m => m.Code == "M01");
            m01Subjects = await db.Subjects.CountAsync(s => s.MajorId == m01.MajorId);
            m01Students = await db.Users.CountAsync(u => u.MajorId == m01.MajorId && u.Role == Roles.Student);
        }
        var html = await admin.GetHtmlAsync("/Major");
        Assert.Contains(code.ToUpperInvariant(), html);
        Assert.Contains($"{m01Subjects} môn", html);
        Assert.Contains($"{m01Students} SV", html);
    }

    [Fact]
    public async Task DuplicateCodeOfSeedMajor_DifferentCase_IsRejectedBySqlQuery_AndNotSaved()
    {
        var admin = await HieuAdminClient.LoginAsync(_factory);

        var response = await admin.PostFormAsync("/Major/Create", "/Major/Create", new Dictionary<string, string>
        {
            ["Code"] = "m01",
            ["Name"] = "Trùng mã"
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Mã chuyên ngành đã tồn tại", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        await using var db = _factory.CreateDbContext();
        Assert.Equal(1, await db.Majors.CountAsync(m => m.Code == "M01"));
    }

    [Fact]
    public async Task Delete_SeedMajorWithForeignKeys_IsBlocked_ButUnusedMajorIsDeleted()
    {
        var admin = await HieuAdminClient.LoginAsync(_factory);
        int m01Id;
        var unused = new Major { Code = UniqueCode("DEL"), Name = "Ngành trống" };
        await using (var db = _factory.CreateDbContext())
        {
            m01Id = (await db.Majors.SingleAsync(m => m.Code == "M01")).MajorId;
            db.Majors.Add(unused);
            await db.SaveChangesAsync();
        }

        var blocked = await admin.PostFormAsync("/Major", $"/Major/Delete/{m01Id}", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, blocked.StatusCode);
        Assert.Contains("Không thể xóa", await admin.GetHtmlAsync("/Major"));

        var deleted = await admin.PostFormAsync("/Major", $"/Major/Delete/{unused.MajorId}", new Dictionary<string, string>());
        Assert.Equal(HttpStatusCode.Redirect, deleted.StatusCode);

        await using var check = _factory.CreateDbContext();
        Assert.True(await check.Majors.AnyAsync(m => m.MajorId == m01Id));
        Assert.False(await check.Majors.AnyAsync(m => m.MajorId == unused.MajorId));
    }

    [Fact]
    public async Task Security_StudentAndAnonymousAreRedirected_AndPostWithoutAntiforgeryIsRejected()
    {
        var student = await HieuAdminClient.LoginAsync(_factory, HieuAdminClient.StudentEmail);
        var studentResponse = await student.Http.GetAsync("/Major");
        Assert.Equal(HttpStatusCode.Redirect, studentResponse.StatusCode);
        Assert.Contains("/Login/Denied", studentResponse.Headers.Location?.OriginalString);

        var anonymousResponse = await HieuAdminClient.CreateAnonymous(_factory).GetAsync("/Major");
        Assert.Equal(HttpStatusCode.Redirect, anonymousResponse.StatusCode);
        Assert.StartsWith("/Login", anonymousResponse.Headers.Location?.AbsolutePath ?? anonymousResponse.Headers.Location?.OriginalString);

        var admin = await HieuAdminClient.LoginAsync(_factory);
        var noToken = await admin.Http.PostAsync("/Major/Create", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Code"] = UniqueCode("CSRF"),
            ["Name"] = "Không token"
        }));
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
    }
}
