using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SIMS.SimsDB.Entities;
using SIMS.Tests.Fakes;

namespace SIMS.Tests.Integration;

[Trait("Category", "SqlServer")]
public sealed class NotificationsControllerHttpTests : IClassFixture<AttendanceSqlServerFixture>
{
    private readonly AttendanceSqlServerFixture _fixture;
    public NotificationsControllerHttpTests(AttendanceSqlServerFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task RealCookieLogin_ShowsOnlyOwnNotificationsAndEncodesTitle()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var own = data.Message() with { Title = "Bài tập <script>alert('x')</script>" };
        await using (var db = _fixture.CreateContext())
        {
            await NotificationTestData.Sink(db).DeliverAsync(own);
            await NotificationTestData.Sink(db).DeliverAsync(data.Message(1) with { Title = "PRIVATE OTHER STUDENT" });
        }
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        await LoginAsync(client, data.StudentEmail);
        var html = await client.GetStringAsync("/Notifications");
        WriteUiSnapshot("notifications-unread.html", html);
        Assert.Single(Regex.Matches(html, "data-notification-id="));
        Assert.DoesNotContain("PRIVATE OTHER STUDENT", html);
        Assert.DoesNotContain("<script>alert('x')</script>", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains("data-unread-count>1", html);
        Assert.Contains("action=\"/Notifications/MarkRead\"", html);
        Assert.Contains("href=\"/Notifications\"", html);
        Assert.NotEmpty(await client.GetStringAsync("/css/notifications.css"));
        Assert.NotEmpty(await client.GetStringAsync("/js/notifications.js"));
    }

    [Fact]
    public async Task MarkRead_UsesAuthenticatedStudent_AndPersistsAfterReload()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var message = data.Message();
        long id;
        await using (var db = _fixture.CreateContext())
        {
            await NotificationTestData.Sink(db).DeliverAsync(message);
            id = (await db.StudentNotifications.SingleAsync(item => item.EventId == message.EventId)).NotificationId;
        }
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        await LoginAsync(client, data.StudentEmail);
        var response = await client.PostAsync("/Notifications/MarkRead", Form(await TokenAsync(client), id,
            ("StudentId", data.Class.StudentIds[1].ToString()), ("actorUserId", data.Class.StudentIds[1].ToString())));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var rawHtml = await client.GetStringAsync(response.Headers.Location!);
        WriteUiSnapshot("notifications-read.html", rawHtml);
        var html = WebUtility.HtmlDecode(rawHtml);
        Assert.Contains("Đã đánh dấu thông báo là đã đọc.", html);
        Assert.Contains("data-unread-count>0", html);
        Assert.DoesNotContain("Đã đánh dấu thông báo là đã đọc.", WebUtility.HtmlDecode(await client.GetStringAsync("/Notifications")));
        using var reconnectedClient = host.CreateClient();
        await LoginAsync(reconnectedClient, data.StudentEmail);
        Assert.Contains("data-unread-count>0", await reconnectedClient.GetStringAsync("/Notifications"));
        await using var read = _fixture.CreateContext();
        Assert.NotNull((await read.StudentNotifications.FindAsync(id))!.ReadAt);
    }

    [Fact]
    public async Task OtherStudentsNotification_Returns404_AndBulkOnlyMarksOwn()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        var own = data.Message();
        var other = data.Message(1);
        long otherId;
        await using (var db = _fixture.CreateContext())
        {
            await NotificationTestData.Sink(db).DeliverAsync(own);
            await NotificationTestData.Sink(db).DeliverAsync(other);
            otherId = (await db.StudentNotifications.SingleAsync(item => item.EventId == other.EventId)).NotificationId;
        }
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        await LoginAsync(client, data.StudentEmail);
        var token = await TokenAsync(client);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.PostAsync("/Notifications/MarkRead", Form(token, otherId))).StatusCode);
        var bulk = await client.PostAsync("/Notifications/MarkAllRead", Form(token, 0, ("unreadOnly", "true"), ("page", "99")));
        Assert.Equal(HttpStatusCode.Redirect, bulk.StatusCode);
        var html = WebUtility.HtmlDecode(await client.GetStringAsync(bulk.Headers.Location!));
        Assert.Contains("Bạn đã đọc hết thông báo", html);
        Assert.DoesNotContain("data-notification-id=", html);
        await using var read = _fixture.CreateContext();
        Assert.NotNull((await read.StudentNotifications.SingleAsync(item => item.EventId == own.EventId)).ReadAt);
        Assert.Null((await read.StudentNotifications.FindAsync(otherId))!.ReadAt);
    }

    [Theory]
    [InlineData("/Notifications/MarkRead")]
    [InlineData("/Notifications/MarkAllRead")]
    public async Task PostWithoutAntiforgery_IsRejected(string path)
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        await LoginAsync(client, data.StudentEmail);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsync(path, Form(null, 1))).StatusCode);
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.GetAsync(path)).StatusCode);
    }

    [Theory]
    [InlineData(Roles.Teacher)]
    [InlineData(Roles.Admin)]
    public async Task NonStudentCookies_AreDenied(string role)
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using (var db = _fixture.CreateContext())
        {
            (await db.Users.FindAsync(data.Class.StudentIds[0]))!.Role = role;
            await db.SaveChangesAsync();
        }
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        await LoginAsync(client, data.StudentEmail);
        var response = await client.GetAsync("/Notifications");
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/Login/Denied", response.Headers.Location!.OriginalString);
    }

    [Fact]
    public async Task AnonymousUser_MustLogin_AndStaleStudentCookieIsRejected()
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        var anonymous = await client.GetAsync("/Notifications");
        Assert.Equal(HttpStatusCode.Redirect, anonymous.StatusCode);
        Assert.Contains("/Login", anonymous.Headers.Location!.OriginalString);
        await LoginAsync(client, data.StudentEmail);
        await using (var db = _fixture.CreateContext())
        {
            (await db.Users.FindAsync(data.Class.StudentIds[0]))!.Role = Roles.Teacher;
            await db.SaveChangesAsync();
        }
        var stale = await client.GetAsync("/Notifications");
        Assert.Equal(HttpStatusCode.Redirect, stale.StatusCode);
        Assert.Contains("/Login/Denied", stale.Headers.Location!.OriginalString);
    }

    [Theory]
    [InlineData("/Notifications?page=0")]
    [InlineData("/Notifications?page=bad")]
    [InlineData("/Notifications?unreadOnly=bad")]
    public async Task InvalidFilters_Return400(string path)
    {
        var data = await NotificationTestData.SeedAsync(_fixture);
        await using var host = await NotificationsHttpTestHost.StartAsync(_fixture);
        using var client = host.CreateClient();
        await LoginAsync(client, data.StudentEmail);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync(path)).StatusCode);
    }

    private static void WriteUiSnapshot(string name, string html)
    {
        var directory = Environment.GetEnvironmentVariable("SIMS_NOTIFICATION_UI_SNAPSHOT");
        if (string.IsNullOrEmpty(directory)) return;
        Directory.CreateDirectory(directory);
        // Chỉ phục vụ kiểm tra hình ảnh; dữ liệu từ host HTTP/SQL riêng, asset dùng host local đang chạy.
        File.WriteAllText(Path.Combine(directory, name), html.Replace("<head>", "<head><base href=\"http://localhost:5053/\">"));
    }

    private static async Task LoginAsync(HttpClient client, string email)
    {
        var loginPage = await client.GetStringAsync("/Login");
        var token = Token(loginPage);
        var response = await client.PostAsync("/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Login.Email"] = email,
            ["Login.Password"] = "test-password-123",
            ["__RequestVerificationToken"] = token
        }));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Dashboard", response.Headers.Location!.OriginalString);
    }

    private static async Task<string> TokenAsync(HttpClient client) => Token(await client.GetStringAsync("/Notifications"));
    private static string Token(string html)
    {
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);
        return WebUtility.HtmlDecode(token);
    }
    private static FormUrlEncodedContent Form(string? token, long id, params (string Key, string Value)[] extra)
    {
        var fields = new Dictionary<string, string> { ["notificationId"] = id.ToString() };
        if (token != null) fields["__RequestVerificationToken"] = token;
        foreach (var item in extra) fields[item.Key] = item.Value;
        return new(fields);
    }
}
