using System.Net;
using System.Text.RegularExpressions;
using Xunit;

namespace SIMS.AttendanceDemo.Tests;

public class DemoHttpTests
{
    private const string SheetUrl = "/Attendance?classRoomId=10&classSessionId=101";

    [Theory]
    [InlineData("Production")]
    [InlineData("Staging")]
    public void Host_RejectsNonDevelopmentEnvironment(string environment)
    {
        Assert.Throws<InvalidOperationException>(() => DemoApplication.Create(new[] { "--environment", environment }));
    }

    [Fact]
    public async Task Host_RendersHonestMemoryNoticeAndServesAssetsLocally()
    {
        await using var host = await DemoTestHost.StartAsync();
        var html = WebUtility.HtmlDecode(await host.Client.GetStringAsync(SheetUrl));

        Assert.Contains("Demo lưu tạm trong bộ nhớ", html);
        Assert.Contains("Không ghi vào database.", html);
        Assert.Contains("Lưu điểm danh", html);
        Assert.Equal(3, Regex.Matches(html, "class=\"attendance-status-group\"").Count);
        Assert.NotEmpty(await host.Client.GetStringAsync("/css/attendance.css"));
        Assert.NotEmpty(await host.Client.GetStringAsync("/css/demo-layout.css"));
        Assert.NotEmpty(await host.Client.GetStringAsync("/js/attendance.js"));
        Assert.Equal("127.0.0.1", host.Client.BaseAddress!.Host);
    }

    [Fact]
    public async Task SaveAndReload_KeepStateInMemoryUntilNewHostStarts()
    {
        await using (var host = await DemoTestHost.StartAsync())
        {
            var fields = await FormAsync(host);
            var response = await host.Client.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields));
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            var savedHtml = WebUtility.HtmlDecode(await host.Client.GetStringAsync(response.Headers.Location!));
            Assert.Contains("Đã lưu điểm danh.", savedHtml);
            Assert.Matches("""<input(?=[^>]*value="P")(?=[^>]*checked="checked")[^>]*>""", savedHtml);
            var reload = WebUtility.HtmlDecode(await host.Client.GetStringAsync(SheetUrl));
            Assert.Matches("""<input(?=[^>]*value="P")(?=[^>]*checked="checked")[^>]*>""", reload);
            Assert.DoesNotContain("Đã lưu điểm danh.", reload);
        }

        await using var restartedHost = await DemoTestHost.StartAsync();
        var initialHtml = WebUtility.HtmlDecode(await restartedHost.Client.GetStringAsync(SheetUrl));
        Assert.Contains("data-total=\"unmarked\">3", initialHtml);
    }

    [Fact]
    public async Task PostWithoutTokenOrWithInvalidStatus_DoesNotChangeData()
    {
        await using var host = await DemoTestHost.StartAsync();
        var fields = await FormAsync(host);
        var token = fields["__RequestVerificationToken"];
        fields.Remove("__RequestVerificationToken");
        var noToken = await host.Client.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.BadRequest, noToken.StatusCode);
        fields["__RequestVerificationToken"] = token;
        fields["Students[1].Status"] = "INVALID";
        var invalid = await host.Client.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        Assert.Contains("data-total=\"unmarked\">3", WebUtility.HtmlDecode(await host.Client.GetStringAsync(SheetUrl)));
    }

    [Fact]
    public async Task HeadersCannotSwitchDemoIdentityOrAccessOtherTeachersClass()
    {
        await using var host = await DemoTestHost.StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/Attendance?classRoomId=11&classSessionId=201");
        request.Headers.Add("X-Test-User", "6");
        request.Headers.Add("X-Test-Role", "ADMIN");

        var response = await host.Client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static async Task<Dictionary<string, string>> FormAsync(DemoTestHost host)
    {
        var html = await host.Client.GetStringAsync(SheetUrl);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);
        return new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = WebUtility.HtmlDecode(token),
            ["ClassRoomId"] = "10", ["ClassSessionId"] = "101",
            ["Students[0].StudentId"] = "21", ["Students[0].Status"] = "P",
            ["Students[1].StudentId"] = "22", ["Students[1].Status"] = "A",
            ["Students[2].StudentId"] = "23", ["Students[2].Status"] = "L"
        };
    }
}
