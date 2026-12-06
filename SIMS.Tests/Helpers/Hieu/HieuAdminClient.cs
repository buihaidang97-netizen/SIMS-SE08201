using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SIMS.Tests.Helpers.Hieu;

/// <summary>
/// HttpClient đã đăng nhập bằng form /Login thật (cookie + antiforgery), không tự theo redirect
/// để test kiểm tra được mã 302 và đích chuyển hướng.
/// </summary>
public sealed partial class HieuAdminClient
{
    public const string AdminEmail = "admin@sims.edu";
    public const string StudentEmail = "an@sims.edu";
    public const string SeedPassword = "123456";

    public HttpClient Http { get; }

    private HieuAdminClient(HttpClient http) => Http = http;

    public static HttpClient CreateAnonymous(HieuWebAppFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true });

    public static async Task<HieuAdminClient> LoginAsync(HieuWebAppFactory factory, string email = AdminEmail)
    {
        var http = CreateAnonymous(factory);
        var token = await GetTokenAsync(http, "/Login");
        var response = await http.PostAsync("/Login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Login.Email"] = email,
            ["Login.Password"] = SeedPassword,
            ["__RequestVerificationToken"] = token
        }));

        if (response.StatusCode != HttpStatusCode.Redirect)
            throw new InvalidOperationException($"Đăng nhập {email} thất bại: HTTP {(int)response.StatusCode}");
        return new HieuAdminClient(http);
    }

    /// <summary>Mở trang chứa form để lấy antiforgery token rồi POST form đó.</summary>
    public async Task<HttpResponseMessage> PostFormAsync(string formPageUrl, string actionUrl, IDictionary<string, string> fields)
    {
        var data = new Dictionary<string, string>(fields)
        {
            ["__RequestVerificationToken"] = await GetTokenAsync(Http, formPageUrl)
        };
        return await Http.PostAsync(actionUrl, new FormUrlEncodedContent(data));
    }

    public async Task<string> GetHtmlAsync(string url)
    {
        var response = await Http.GetAsync(url);
        response.EnsureSuccessStatusCode();
        return WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
    }

    public static async Task<string> GetTokenAsync(HttpClient http, string url)
    {
        var html = await http.GetStringAsync(url);
        var match = TokenRegex().Match(html);
        if (!match.Success)
            throw new InvalidOperationException($"Trang {url} không có antiforgery token.");
        return match.Groups[1].Value;
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex TokenRegex();
}
