using Microsoft.Extensions.DependencyInjection;
using SIMS.Interfaces;
using SIMS.Repositories;
using SIMS.Services;

namespace SIMS.Tests.Helpers;

// Host SQL/HTTP dùng đăng nhập mật khẩu thật; các kênh ngoài bị chặn trong test.
internal static class PasswordLoginTestServices
{
    public static IServiceCollection AddPasswordLoginForTests(this IServiceCollection services)
    {
        services.AddHttpContextAccessor();
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddScoped<IMajorRepository, MajorRepository>();
        services.AddScoped<IMajorService, MajorService>();
        services.AddScoped<UserService>();
        services.AddScoped<IUserService>(provider => provider.GetRequiredService<UserService>());
        services.AddScoped<IAuthUserService>(provider => provider.GetRequiredService<UserService>());
        services.AddScoped<IProfileService>(provider => provider.GetRequiredService<UserService>());
        services.AddScoped<IAuthCookieService, AuthCookieService>();
        services.AddScoped<IOtpService, OtpService>();
        services.AddSingleton<IEmailSender, NoExternalEmail>();
        services.AddSingleton<IFirebaseTokenVerifier, NoExternalFirebase>();
        services.AddDistributedMemoryCache();
        services.AddSession();
        return services;
    }

    private sealed class NoExternalEmail : IEmailSender
    {
        public bool IsConfigured => false;
        public Task<bool> SendAsync(string toEmail, string subject, string htmlBody)
            => throw new InvalidOperationException("Password-login tests must not send email.");
    }

    private sealed class NoExternalFirebase : IFirebaseTokenVerifier
    {
        public Task<FirebaseUser> VerifyAsync(string idToken)
            => throw new InvalidOperationException("Password-login tests must not contact Firebase.");
    }
}
