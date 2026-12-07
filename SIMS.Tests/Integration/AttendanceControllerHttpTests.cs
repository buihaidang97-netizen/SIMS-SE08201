using System.Net;
using System.Text.RegularExpressions;
using SIMS.Models;
using SIMS.Tests.Fakes;
using Xunit;

namespace SIMS.Tests.Integration;

public class AttendanceControllerHttpTests
{
    private const string SheetUrl = "/Attendance?classRoomId=10&classSessionId=101";

    [Fact]
    public async Task Get_LoadsServiceDataAndSaveForm()
    {
        await using var host = await AttendanceHttpTestHost.StartAsync();
        var response = await host.Client.GetAsync(SheetUrl);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("action=\"/Attendance/Save\"", html);
        Assert.Contains("Lưu điểm danh", html);
        Assert.Contains("Chưa có mã sinh viên", html);
        Assert.DoesNotContain("Bản xem thử", html);
        Assert.Equal(3, Regex.Matches(html, "class=\"attendance-status-group\"").Count);
    }

    [Fact]
    public async Task Save_UsesAuthenticatedActor_IgnoresPostedIdentity_AndRedirectsToRead()
    {
        await using var host = await AttendanceHttpTestHost.StartAsync();
        var token = await TokenAsync(host);
        var fields = Form(token);
        fields["TeacherId"] = "6";
        fields["actorUserId"] = "6";
        fields["Students[0].FullName"] = "FORGED NAME";
        var response = await host.Client.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields));

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(1, host.Repository.Commits);
        Assert.Equal(3, host.Repository.SavedMarks.Count);
        var redirect = response.Headers.Location!;
        var read = await host.Client.GetAsync(redirect);
        var html = WebUtility.HtmlDecode(await read.Content.ReadAsStringAsync());
        Assert.Contains("Đã lưu điểm danh.", html);
        Assert.DoesNotContain("FORGED NAME", html);
        Assert.Matches("""<input(?=[^>]*value="P")(?=[^>]*checked="checked")[^>]*>""", html);
        var refresh = WebUtility.HtmlDecode(await host.Client.GetStringAsync(redirect));
        Assert.DoesNotContain("Đã lưu điểm danh.", refresh);
        Assert.Equal(1, host.Repository.Commits);
    }

    [Theory]
    [InlineData("STUDENT", "21", HttpStatusCode.Forbidden)]
    [InlineData("ADMIN", "5", HttpStatusCode.Forbidden)]
    [InlineData("ANONYMOUS", "5", HttpStatusCode.Unauthorized)]
    [InlineData("TEACHER", "6", HttpStatusCode.Forbidden)]
    [InlineData("TEACHER", "MISSING", HttpStatusCode.Forbidden)]
    [InlineData("TEACHER", "invalid", HttpStatusCode.Forbidden)]
    public async Task Get_RejectsUntrustedOrUnauthorizedIdentity(string role, string userId, HttpStatusCode expected)
    {
        await using var host = await AttendanceHttpTestHost.StartAsync();
        using var request = new HttpRequestMessage(HttpMethod.Get, SheetUrl);
        request.Headers.Add("X-Test-Role", role);
        request.Headers.Add("X-Test-User", userId);
        var response = await host.Client.SendAsync(request);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(0, host.Repository.RosterReads);
        Assert.Equal(0, host.Repository.Writes);
    }

    [Fact]
    public async Task Post_WithoutAntiforgery_DoesNotWrite()
    {
        await using var host = await AttendanceHttpTestHost.StartAsync();
        var response = await host.Client.PostAsync("/Attendance/Save", new FormUrlEncodedContent(Form(null)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(0, host.Repository.Writes);
    }

    [Theory]
    [InlineData("")]
    [InlineData("INVALID")]
    public async Task Post_InvalidNestedStatus_RendersCorrectRowAndDoesNotSave(string status)
    {
        await using var host = await AttendanceHttpTestHost.StartAsync();
        var fields = Form(await TokenAsync(host));
        // Reordered POST: row zero is student Châu, not An in canonical service order.
        fields["Students[0].StudentId"] = "23";
        fields["Students[0].Status"] = status;
        fields["Students[2].StudentId"] = "21";
        var response = await host.Client.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields));
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var firstRow = Regex.Match(html, "<tbody>\\s*<tr>(.*?)</tr>", RegexOptions.Singleline).Groups[1].Value;
        Assert.Contains("Châu", firstRow);
        Assert.Contains("data-valmsg-for=\"Students[0].Status\"", firstRow);
        Assert.Contains("field-validation-error", firstRow);
        Assert.Equal(0, host.Repository.Writes);
        Assert.DoesNotContain("Đã lưu điểm danh.", html);
    }

    [Fact]
    public async Task Post_RosterChanged_ReloadsTrustedStudentsAndDropsStaleAttemptedValues()
    {
        await using var host = await AttendanceHttpTestHost.StartAsync();
        var fields = Form(await TokenAsync(host));
        host.Repository.Enrollments.RemoveAll(student => student.StudentId == 22);
        var response = await host.Client.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields));
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(2, Regex.Matches(html, "class=\"attendance-status-group\"").Count);
        Assert.DoesNotContain("value=\"22\"", html);
        Assert.Contains("Đã nạp lại dữ liệu hiện tại", html);
        Assert.Equal(0, host.Repository.Writes);
    }

    [Theory]
    [InlineData("Status")]
    [InlineData("Note")]
    public async Task Post_ServiceRowError_MapsToCorrectStudentAfterReordering(string field)
    {
        await using var host = await AttendanceHttpTestHost.StartAsync(service => new AttendanceServiceStub(service)
        {
            SaveResult = AttendanceResult<int>.Failure(AttendanceResultCode.InvalidRequest,
                new AttendanceError("Lỗi nghiệp vụ từ Service.", 0, field))
        });
        var fields = Form(await TokenAsync(host));
        fields["Students[0].StudentId"] = "23";
        fields["Students[2].StudentId"] = "21";

        var response = await host.Client.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields));
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        var firstRow = Regex.Match(html, "<tbody>\\s*<tr>(.*?)</tr>", RegexOptions.Singleline).Groups[1].Value;

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Châu", firstRow);
        Assert.Contains("Lỗi nghiệp vụ từ Service.", firstRow);
        Assert.Contains($"data-valmsg-for=\"Students[0].{field}\"", firstRow);
        Assert.Equal(0, host.Repository.Writes);
    }

    [Fact]
    public async Task Get_PreviewKeepsCheckOnlyBehaviorWithSharedView()
    {
        await using var host = await AttendanceHttpTestHost.StartAsync();
        var html = WebUtility.HtmlDecode(await host.Client.GetStringAsync("/AttendancePreview?classRoomId=10&classSessionId=101"));

        Assert.Contains("Bản xem thử", html);
        Assert.Contains("action=\"/AttendancePreview/Check\"", html);
        Assert.Contains("Kiểm tra điểm danh", html);
        Assert.DoesNotContain("action=\"/Attendance/Save\"", html);
        Assert.Empty(host.Repository.SavedMarks);
    }

    [Fact]
    public async Task Post_ChangedOwner_DoesNotReadOrRedisplayStudentList()
    {
        await using var host = await AttendanceHttpTestHost.StartAsync();
        var fields = Form(await TokenAsync(host));
        var readsBeforePost = host.Repository.RosterReads;
        host.Repository.Classes[0] = host.Repository.Classes[0] with { TeacherId = 6 };
        var response = await host.Client.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal(readsBeforePost, host.Repository.RosterReads);
        Assert.Equal(0, host.Repository.Writes);
    }

    [Fact]
    public async Task Post_WriteFailure_PreservesChoicesAndDoesNotShowSuccess()
    {
        await using var host = await AttendanceHttpTestHost.StartAsync();
        var fields = Form(await TokenAsync(host));
        host.Repository.FailAfterWrites = 1;
        var response = await host.Client.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields));
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Matches("""<input(?=[^>]*value="P")(?=[^>]*checked="checked")[^>]*>""", html);
        Assert.DoesNotContain("Đã lưu điểm danh.", html);
        Assert.DoesNotContain("Database write details", html);
        Assert.Empty(host.Repository.SavedMarks);
    }

    [Fact]
    public async Task Get_UnavailableData_Returns503InsteadOfEmptySuccess()
    {
        await using var host = await AttendanceHttpTestHost.StartAsync();
        host.Repository.FailRead = true;
        var response = await host.Client.GetAsync(SheetUrl);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.DoesNotContain("connection details", await response.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/Attendance?classSessionId=101", HttpStatusCode.BadRequest)]
    [InlineData("/Attendance?classRoomId=bad", HttpStatusCode.BadRequest)]
    [InlineData("/Attendance?classRoomId=10&classSessionId=201", HttpStatusCode.BadRequest)]
    [InlineData("/Attendance?classRoomId=10&classSessionId=999", HttpStatusCode.NotFound)]
    public async Task Get_InvalidSelection_DoesNotExposeStudents(string url, HttpStatusCode expected)
    {
        await using var host = await AttendanceHttpTestHost.StartAsync();
        var response = await host.Client.GetAsync(url);

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(0, host.Repository.RosterReads);
    }

    [Fact]
    public async Task Post_Note_PersistsEscapesMarkupAndCanBeCleared()
    {
        await using var host = await AttendanceHttpTestHost.StartAsync();
        var fields = Form(await TokenAsync(host));
        const string note = "Nghỉ có phép\n<script>alert('x')</script>";
        fields["Students[0].Note"] = note;
        var response = await host.Client.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(note, host.Repository.SavedNotes[(101, 21)]);
        var html = await host.Client.GetStringAsync(response.Headers.Location!);
        Assert.DoesNotContain("<script>alert('x')</script>", html);
        Assert.Contains("&lt;script&gt;", html);
        Assert.Contains(note, WebUtility.HtmlDecode(html));
        Assert.Contains("maxlength=\"500\"", html);

        fields = Form(await TokenAsync(host));
        fields["Students[0].Note"] = "";
        Assert.Equal(HttpStatusCode.Redirect,
            (await host.Client.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields))).StatusCode);
        Assert.Null(host.Repository.SavedNotes[(101, 21)]);
    }

    [Fact]
    public async Task Post_NoteTooLong_RejectsAndPreservesTextForCorrectReorderedStudent()
    {
        await using var host = await AttendanceHttpTestHost.StartAsync();
        var fields = Form(await TokenAsync(host));
        fields["Students[0].StudentId"] = "23";
        fields["Students[2].StudentId"] = "21";
        fields["Students[0].Note"] = new string('x', 501);
        var response = await host.Client.PostAsync("/Attendance/Save", new FormUrlEncodedContent(fields));
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        var firstRow = Regex.Match(html, "<tbody>\\s*<tr>(.*?)</tr>", RegexOptions.Singleline).Groups[1].Value;

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Châu", firstRow);
        Assert.Contains("data-valmsg-for=\"Students[0].Note\"", firstRow);
        Assert.Contains("Ghi chú không được quá 500 ký tự.", firstRow);
        Assert.Contains(new string('x', 501), firstRow);
        Assert.Equal(0, host.Repository.Writes);
    }

    [Fact]
    public async Task Get_SessionCards_ShowOnlyOwnedClassesAndStoredCounts_WithoutLoadingRoster()
    {
        await using var host = await AttendanceHttpTestHost.StartAsync();
        host.Repository.SavedMarks[(101, 21)] = "P";
        host.Repository.SavedMarks[(101, 22)] = "A";
        host.Repository.SavedMarks[(101, 23)] = "L";
        var html = WebUtility.HtmlDecode(await host.Client.GetStringAsync("/Attendance"));

        Assert.Equal(2, Regex.Matches(html, "data-session-id=").Count);
        Assert.Contains("data-session-id=\"101\"", html);
        Assert.Contains("data-session-id=\"102\"", html);
        Assert.DoesNotContain("data-session-id=\"201\"", html);
        Assert.Contains("1 Có mặt", html);
        Assert.Contains("1 Muộn", html);
        Assert.Contains("1 Vắng", html);
        Assert.Contains("Đã có điểm danh", html);
        Assert.Contains("Bắt đầu điểm danh", html);
        // LIVE belongs to the real clock; historical session cards must not claim to be live.
        Assert.Contains("data-vietnam-clock", html);
        var sessionCards = Regex.Matches(html, "<article[^>]*data-session-id=.*?</article>", RegexOptions.Singleline);
        Assert.Equal(2, sessionCards.Count);
        Assert.All(sessionCards.Cast<Match>(), card => Assert.DoesNotContain("LIVE", card.Value));
        Assert.Equal(0, host.Repository.RosterReads);
        Assert.DoesNotContain("attendance-form", html);

        var empty = WebUtility.HtmlDecode(await host.Client.GetStringAsync("/Attendance?classRoomId=12"));
        Assert.Contains("Chưa có buổi học", empty);
        Assert.DoesNotContain("data-session-id=", empty);
    }

    private static async Task<string> TokenAsync(AttendanceHttpTestHost host)
    {
        var html = await host.Client.GetStringAsync(SheetUrl);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        Assert.NotEmpty(token);
        return WebUtility.HtmlDecode(token);
    }

    private static Dictionary<string, string> Form(string? token)
    {
        var fields = new Dictionary<string, string>
        {
            ["ClassRoomId"] = "10",
            ["ClassSessionId"] = "101",
            ["Students[0].StudentId"] = "21",
            ["Students[0].Status"] = "P",
            ["Students[1].StudentId"] = "22",
            ["Students[1].Status"] = "A",
            ["Students[2].StudentId"] = "23",
            ["Students[2].Status"] = "L"
        };
        if (token != null) fields["__RequestVerificationToken"] = token;
        return fields;
    }
}
