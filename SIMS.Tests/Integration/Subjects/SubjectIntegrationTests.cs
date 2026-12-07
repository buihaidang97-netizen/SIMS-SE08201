using System.Net;
using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Helpers.Hieu;

namespace SIMS.Tests.Integration.Subjects;

/// <summary>
/// Điểm nối HTTP → SubjectController → SubjectService → SubjectRepository → SQL Server thật:
/// transaction giữ majors_subjects khớp Subject.MajorId, FK Restrict (classrooms, PrerequisiteId).
/// Dữ liệu DbSeeder: môn SUB01..SUB15 đều đã có lớp.
/// </summary>
[Trait("Category", "SqlServer")]
public sealed class SubjectIntegrationTests : IClassFixture<HieuWebAppFactory>
{
    private readonly HieuWebAppFactory _factory;

    public SubjectIntegrationTests(HieuWebAppFactory factory)
    {
        _factory = factory;
    }

    private static string UniqueCode(string prefix) => prefix + Guid.NewGuid().ToString("N")[..6];

    private async Task<(int M01, int M02)> SeedMajorIdsAsync()
    {
        await using var db = _factory.CreateDbContext();
        var ids = await db.Majors.Where(m => m.Code == "M01" || m.Code == "M02")
            .ToDictionaryAsync(m => m.Code, m => m.MajorId);
        return (ids["M01"], ids["M02"]);
    }

    private static Dictionary<string, string> Form(string code, int majorId, int credits = 3, int? prerequisiteId = null, int subjectId = 0) => new()
    {
        ["SubjectId"] = subjectId.ToString(),
        ["Code"] = code,
        ["Name"] = "Môn tích hợp " + code,
        ["Credits"] = credits.ToString(),
        ["MajorId"] = majorId.ToString(),
        ["PrerequisiteId"] = prerequisiteId?.ToString() ?? "",
        ["Description"] = ""
    };

    private async Task<Subject> CreateViaHttpAsync(HieuAdminClient admin, string code, int majorId, int credits = 3, int? prerequisiteId = null)
    {
        var response = await admin.PostFormAsync("/Subject/Create", "/Subject/Create", Form(code, majorId, credits, prerequisiteId));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var db = _factory.CreateDbContext();
        return await db.Subjects.AsNoTracking().SingleAsync(s => s.Code == code.ToUpperInvariant());
    }

    [Fact]
    public async Task Create_SavesSubjectAndExactlyOneMajorSubjectLink_InSqlTransaction()
    {
        var admin = await HieuAdminClient.LoginAsync(_factory);
        var (m01, _) = await SeedMajorIdsAsync();
        int prerequisiteId;
        await using (var db = _factory.CreateDbContext())
            prerequisiteId = (await db.Subjects.SingleAsync(s => s.Code == "SUB01")).SubjectId;
        var code = UniqueCode("web");

        var saved = await CreateViaHttpAsync(admin, code, m01, credits: 10, prerequisiteId: prerequisiteId);

        Assert.Equal((m01, 10, (int?)prerequisiteId), (saved.MajorId, saved.Credits, saved.PrerequisiteId));
        await using var check = _factory.CreateDbContext();
        var link = await check.MajorSubjects.SingleAsync(ms => ms.SubjectId == saved.SubjectId);
        Assert.Equal(m01, link.MajorId);
        Assert.Contains(code.ToUpperInvariant(), await admin.GetHtmlAsync("/Subject"));
    }

    [Fact]
    public async Task Edit_ChangeMajor_MovesMajorSubjectLinkInSql()
    {
        var admin = await HieuAdminClient.LoginAsync(_factory);
        var (m01, m02) = await SeedMajorIdsAsync();
        var subject = await CreateViaHttpAsync(admin, UniqueCode("mov"), m01);

        var response = await admin.PostFormAsync($"/Subject/Edit/{subject.SubjectId}", "/Subject/Edit",
            Form(subject.Code, m02, credits: 4, subjectId: subject.SubjectId));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var db = _factory.CreateDbContext();
        Assert.Equal(m02, (await db.Subjects.SingleAsync(s => s.SubjectId == subject.SubjectId)).MajorId);
        var links = await db.MajorSubjects.Where(ms => ms.SubjectId == subject.SubjectId).ToListAsync();
        Assert.Equal(m02, Assert.Single(links).MajorId);
    }

    [Fact]
    public async Task Delete_SubjectUsedAsPrerequisite_ClearsReferenceBeforeDelete_SoForeignKeyDoesNotFail()
    {
        var admin = await HieuAdminClient.LoginAsync(_factory);
        var (m01, _) = await SeedMajorIdsAsync();
        var prf = await CreateViaHttpAsync(admin, UniqueCode("prf"), m01);
        var pro = await CreateViaHttpAsync(admin, UniqueCode("pro"), m01, prerequisiteId: prf.SubjectId);

        var response = await admin.PostFormAsync("/Subject", $"/Subject/Delete/{prf.SubjectId}", new Dictionary<string, string>());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        await using var db = _factory.CreateDbContext();
        Assert.False(await db.Subjects.AnyAsync(s => s.SubjectId == prf.SubjectId));
        Assert.False(await db.MajorSubjects.AnyAsync(ms => ms.SubjectId == prf.SubjectId));
        Assert.Null((await db.Subjects.SingleAsync(s => s.SubjectId == pro.SubjectId)).PrerequisiteId);
    }

    [Fact]
    public async Task Delete_SeedSubjectWithClass_IsBlocked_AndRowRemains()
    {
        var admin = await HieuAdminClient.LoginAsync(_factory);
        int sub02Id;
        await using (var db = _factory.CreateDbContext())
        {
            sub02Id = (await db.Subjects.SingleAsync(s => s.Code == "SUB02")).SubjectId;
            Assert.True(await db.ClassRooms.AnyAsync(c => c.SubjectId == sub02Id));
        }

        var response = await admin.PostFormAsync("/Subject", $"/Subject/Delete/{sub02Id}", new Dictionary<string, string>());

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("Không thể xóa", await admin.GetHtmlAsync("/Subject"));
        await using var check = _factory.CreateDbContext();
        Assert.True(await check.Subjects.AnyAsync(s => s.SubjectId == sub02Id));
    }

    [Fact]
    public async Task Security_StudentAndAnonymousAreRedirected_AndPostWithoutAntiforgeryIsRejected()
    {
        var student = await HieuAdminClient.LoginAsync(_factory, HieuAdminClient.StudentEmail);
        var studentResponse = await student.Http.GetAsync("/Subject/Create");
        Assert.Equal(HttpStatusCode.Redirect, studentResponse.StatusCode);
        Assert.Contains("/Login/Denied", studentResponse.Headers.Location?.OriginalString);

        var anonymousResponse = await HieuAdminClient.CreateAnonymous(_factory).GetAsync("/Subject");
        Assert.Equal(HttpStatusCode.Redirect, anonymousResponse.StatusCode);
        Assert.Contains("/Login", anonymousResponse.Headers.Location?.OriginalString);

        var admin = await HieuAdminClient.LoginAsync(_factory);
        var (m01, _) = await SeedMajorIdsAsync();
        var noToken = await admin.Http.PostAsync("/Subject/Create", new FormUrlEncodedContent(Form(UniqueCode("csrf"), m01)));
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
    }
}
