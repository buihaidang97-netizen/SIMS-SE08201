using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SIMS.Interfaces;
using SIMS.Models;

namespace SIMS.Services;

public class FirebaseTokenVerifier : IFirebaseTokenVerifier
{
    // Khóa công khai của Google để kiểm chữ ký token Firebase.
    private const string JwksUrl = "https://www.googleapis.com/service_accounts/v1/jwk/securetoken@system.gserviceaccount.com";

    private readonly IHttpClientFactory _http;
    private readonly IMemoryCache _cache;
    private readonly FirebaseOptions _options;

    public FirebaseTokenVerifier(IHttpClientFactory http, IMemoryCache cache, IOptions<FirebaseOptions> options)
    {
        _http = http;
        _cache = cache;
        _options = options.Value;
    }

    public async Task<FirebaseUser> VerifyAsync(string idToken)
    {
        if (!_options.Enabled)
            throw new InvalidOperationException("Chưa cấu hình Firebase (ProjectId/ApiKey).");

        var parameters = new TokenValidationParameters
        {
            ValidIssuer = $"https://securetoken.google.com/{_options.ProjectId}",
            ValidAudience = _options.ProjectId,
            IssuerSigningKeys = await GetSigningKeysAsync(),
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };

        var handler = new JwtSecurityTokenHandler { MapInboundClaims = false };
        var principal = handler.ValidateToken(idToken, parameters, out _);

        var email = principal.FindFirst("email")?.Value
                    ?? principal.FindFirst(System.Security.Claims.ClaimTypes.Email)?.Value;
        if (string.IsNullOrEmpty(email))
            throw new SecurityTokenException("Token không chứa email.");

        var uid = principal.FindFirst("user_id")?.Value
                  ?? principal.FindFirst(JwtRegisteredClaimNames.Sub)?.Value
                  ?? principal.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                  ?? "";
        var name = principal.FindFirst("name")?.Value ?? email;

        return new FirebaseUser(uid, email, name);
    }

    private async Task<IList<SecurityKey>> GetSigningKeysAsync()
    {
        var keys = await _cache.GetOrCreateAsync("firebase_jwks", async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
            var json = await _http.CreateClient().GetStringAsync(JwksUrl);
            return new JsonWebKeySet(json).GetSigningKeys();
        });
        return keys ?? new List<SecurityKey>();
    }
}
