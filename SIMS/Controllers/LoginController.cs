using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers;

public class LoginController : Controller
{
    private const string PendingKey = "pending_otp";
    private const string ResetOkKey = "reset_ok";
    private const int OtpLength = 6;
    private const int MaxAttempts = 5;
    private static readonly TimeSpan OtpLifetime = TimeSpan.FromMinutes(2);

    private readonly IUserService _users;
    private readonly IFirebaseTokenVerifier _firebase;
    private readonly IEmailSender _email;

    public LoginController(IUserService users, IFirebaseTokenVerifier firebase, IEmailSender email)
    {
        _users = users;
        _firebase = firebase;
        _email = email;
    }

    [HttpGet]
    public IActionResult Index()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Dashboard");
        return View("Auth", new AuthViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index([Bind(Prefix = "Login")] LoginViewModel login)
    {
        if (!ModelState.IsValid)
            return View("Auth", new AuthViewModel { Login = login, Mode = "login" });

        var user = await _users.LoginAsync(login.Email, login.Password);
        if (user == null)
        {
            ModelState.AddModelError(string.Empty, "Email hoặc mật khẩu không đúng.");
            return View("Auth", new AuthViewModel { Login = login, Mode = "login" });
        }

        await SignInAsync(user);
        return RedirectToAction("Index", "Dashboard");
    }

    [HttpGet]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Dashboard");
        return View("Auth", new AuthViewModel { Mode = "register" });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register([Bind(Prefix = "Register")] RegisterViewModel register)
    {
        if (!ModelState.IsValid)
            return View("Auth", new AuthViewModel { Register = register, Mode = "register" });

        if (await _users.EmailExistsAsync(register.Email))
        {
            ModelState.AddModelError("Register.Email", $"Email {register.Email} đã tồn tại.");
            return View("Auth", new AuthViewModel { Register = register, Mode = "register" });
        }

        await IssueOtpAsync(new PendingOtp
        {
            Purpose = "register",
            Email = register.Email.Trim(),
            FullName = register.FullName.Trim(),
            Phone = register.Phone.Trim(),
            StudentCode = string.IsNullOrWhiteSpace(register.StudentCode) ? null : register.StudentCode.Trim(),
            Password = register.Password
        });
        return RedirectToAction(nameof(Otp));
    }

    [HttpGet]
    public IActionResult Otp()
    {
        var pending = LoadPending();
        if (pending == null)
            return RedirectToAction(nameof(Index));
        return View(OtpVm(pending));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Otp(string code)
    {
        var ajax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";
        var pending = LoadPending();
        if (pending == null)
            return ajax ? Json(new { ok = false, redirect = Url.Action(nameof(Index)) }) : RedirectToAction(nameof(Index));

        var back = pending.Purpose == "reset" ? nameof(Forgot) : nameof(Register);

        if (DateTime.UtcNow > pending.ExpiresAt)
        {
            ClearPending();
            const string expired = "Mã đã hết hạn, vui lòng thử lại.";
            if (ajax) return Json(new { ok = false, message = expired, redirect = Url.Action(back) });
            TempData["AuthError"] = expired;
            return RedirectToAction(back);
        }

        if ((code ?? "").Trim() != pending.Code)
        {
            pending.Attempts++;
            if (pending.Attempts >= MaxAttempts)
            {
                ClearPending();
                const string tooMany = "Bạn đã nhập sai quá nhiều lần, vui lòng thử lại.";
                if (ajax) return Json(new { ok = false, message = tooMany, redirect = Url.Action(back) });
                TempData["AuthError"] = tooMany;
                return RedirectToAction(back);
            }
            SavePending(pending);
            var wrong = $"Mã không đúng. Còn {MaxAttempts - pending.Attempts} lần thử.";
            if (ajax) return Json(new { ok = false, message = wrong });
            ModelState.AddModelError(string.Empty, wrong);
            return View(OtpVm(pending));
        }

        if (pending.Purpose == "register")
        {
            var user = new User
            {
                FullName = pending.FullName ?? "",
                Email = pending.Email,
                Phone = pending.Phone ?? "",
                StudentCode = pending.StudentCode,
                Role = Roles.Student
            };
            try
            {
                await _users.CreateAsync(user, pending.Password ?? "");
            }
            catch (InvalidOperationException)
            {
                ClearPending();
                if (ajax) return Json(new { ok = false, message = "Email đã tồn tại.", redirect = Url.Action(nameof(Register)) });
                TempData["AuthError"] = "Email đã tồn tại.";
                return RedirectToAction(nameof(Register));
            }
            ClearPending();
            await SignInAsync(user);
            var home = Url.Action("Index", "Dashboard");
            return ajax ? Json(new { ok = true, redirect = home }) : Redirect(home!);
        }

        ClearPending();
        HttpContext.Session.SetString(ResetOkKey, pending.Email);
        var reset = Url.Action(nameof(ResetPassword));
        return ajax ? Json(new { ok = true, redirect = reset }) : Redirect(reset!);
    }

    [HttpGet]
    public IActionResult OtpPreview()
    {
        var pending = new PendingOtp
        {
            Purpose = "register",
            Email = $"otptest_{Guid.NewGuid():N}@sims.local",
            Code = NewCode(),
            ExpiresAt = DateTime.UtcNow.Add(OtpLifetime),
            FullName = "Người Thử",
            Phone = "0900000000",
            Password = "preview123"
        };
        SavePending(pending);
        return View("Otp", new OtpViewModel { Email = "ban@example.com", Length = OtpLength, Purpose = "register", DevCode = pending.Code });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendOtp()
    {
        var pending = LoadPending();
        if (pending == null)
            return RedirectToAction(nameof(Index));

        pending.Attempts = 0;
        await IssueOtpAsync(pending);
        return RedirectToAction(nameof(Otp));
    }

    [HttpGet]
    public IActionResult Forgot()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Dashboard");
        return View(new ForgotPasswordViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Forgot(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        if (!await _users.EmailExistsAsync(model.Email))
        {
            ModelState.AddModelError(nameof(model.Email), "Email này chưa có tài khoản.");
            return View(model);
        }

        await IssueOtpAsync(new PendingOtp { Purpose = "reset", Email = model.Email.Trim() });
        return RedirectToAction(nameof(Otp));
    }

    [HttpGet]
    public IActionResult ResetPassword()
    {
        var email = HttpContext.Session.GetString(ResetOkKey);
        if (string.IsNullOrEmpty(email))
            return RedirectToAction(nameof(Forgot));
        ViewData["Email"] = email;
        return View(new ResetPasswordViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        var email = HttpContext.Session.GetString(ResetOkKey);
        if (string.IsNullOrEmpty(email))
            return RedirectToAction(nameof(Forgot));

        ViewData["Email"] = email;
        if (!ModelState.IsValid)
            return View(model);

        var user = await _users.GetByEmailAsync(email);
        if (user == null)
        {
            HttpContext.Session.Remove(ResetOkKey);
            TempData["AuthError"] = "Không tìm thấy tài khoản.";
            return RedirectToAction(nameof(Index));
        }

        await _users.UpdateAsync(user, model.Password);
        HttpContext.Session.Remove(ResetOkKey);
        TempData["AuthOk"] = "Đã đặt lại mật khẩu. Hãy đăng nhập bằng mật khẩu mới.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Firebase(string idToken, bool rulesViewed, bool acceptRules)
    {
        if (string.IsNullOrWhiteSpace(idToken))
            return RedirectToAction(nameof(Index));

        FirebaseUser fbUser;
        try
        {
            fbUser = await _firebase.VerifyAsync(idToken);
        }
        catch
        {
            TempData["AuthError"] = "Đăng nhập mạng xã hội thất bại, thử lại.";
            return RedirectToAction(nameof(Index));
        }

        if ((!rulesViewed || !acceptRules) && !await _users.EmailExistsAsync(fbUser.Email))
        {
            ViewData["PendingGoogleToken"] = idToken;
            return View("Auth", new AuthViewModel { Mode = "login" });
        }
        var user = await _users.ProvisionExternalAsync(fbUser.Email, fbUser.Name);
        var needProfile = !_users.IsProfileComplete(user);
        await SignInAsync(user, needProfile);
        if (needProfile)
            return RedirectToAction("Index", "Profile");
        return RedirectToAction("Index", "Dashboard");
    }

    private OtpViewModel OtpVm(PendingOtp pending) => new()
    {
        Email = pending.Email,
        Length = OtpLength,
        Purpose = pending.Purpose,
        DevCode = _email.IsConfigured ? null : pending.Code
    };

    private async Task IssueOtpAsync(PendingOtp pending)
    {
        pending.Code = NewCode();
        pending.ExpiresAt = DateTime.UtcNow.Add(OtpLifetime);
        SavePending(pending);

        var body = $"<p>Mã xác thực SIMS của bạn là:</p>"
                 + $"<p style=\"font-size:28px;font-weight:700;letter-spacing:6px\">{pending.Code}</p>"
                 + $"<p>Mã có hiệu lực trong {OtpLifetime.TotalMinutes:0} phút.</p>";
        await _email.SendAsync(pending.Email, "Mã xác thực SIMS", body);
    }

    private static string NewCode() => RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D" + OtpLength);

    private PendingOtp? LoadPending()
    {
        var json = HttpContext.Session.GetString(PendingKey);
        return string.IsNullOrEmpty(json) ? null : JsonSerializer.Deserialize<PendingOtp>(json);
    }

    private void SavePending(PendingOtp p) => HttpContext.Session.SetString(PendingKey, JsonSerializer.Serialize(p));

    private void ClearPending() => HttpContext.Session.Remove(PendingKey);

    private async Task SignInAsync(User user, bool profileIncomplete = false)
    {
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role)
        };
        if (profileIncomplete)
            claims.Add(new Claim("profile_incomplete", "true"));
        var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, new ClaimsPrincipal(identity));
    }

    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Index));
    }

    public IActionResult Denied() => Content("Bạn không có quyền truy cập trang này.");
}
