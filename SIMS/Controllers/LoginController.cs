using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SIMS.Interfaces;
using SIMS.Models;
using SIMS.SimsDB.Entities;

namespace SIMS.Controllers;

public class LoginController : Controller
{
    private readonly IAuthUserService _users;
    private readonly IMajorService _majors;
    private readonly IOtpService _otp;
    private readonly IAuthCookieService _cookie;
    private readonly IFirebaseTokenVerifier _firebase;
    private readonly IPasswordHasher _hasher;
    private readonly IWebHostEnvironment _env;

    public LoginController(
        IAuthUserService users,
        IMajorService majors,
        IOtpService otp,
        IAuthCookieService cookie,
        IFirebaseTokenVerifier firebase,
        IPasswordHasher hasher,
        IWebHostEnvironment env)
    {
        _users = users;
        _majors = majors;
        _otp = otp;
        _cookie = cookie;
        _firebase = firebase;
        _hasher = hasher;
        _env = env;
    }

    private async Task<AuthViewModel> BuildAuthVmAsync(
        string mode = "login",
        LoginViewModel? login = null,
        RegisterViewModel? register = null) => new()
    {
        Mode = mode,
        Login = login ?? new LoginViewModel(),
        Register = register ?? new RegisterViewModel(),
        Majors = await _majors.GetAllAsync()
    };

    /// <summary>Mở trang đăng nhập (nếu đã đăng nhập thì chuyển thẳng sang Dashboard).</summary>
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Dashboard");
        return View("Auth", await BuildAuthVmAsync("login"));
    }

    /// <summary>Xử lý đăng nhập: kiểm tra mật khẩu BCrypt, nếu chưa Active chuyển sang AccountStatus, ngược lại cấp Cookie vào Dashboard.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index([Bind(Prefix = "Login")] LoginViewModel login)
    {
        if (!ModelState.IsValid)
            return View("Auth", await BuildAuthVmAsync("login", login: login));

        var user = await _users.LoginAsync(login.Email, login.Password);
        if (user == null)
        {
            ModelState.AddModelError(string.Empty, "Email hoặc mật khẩu không đúng.");
            return View("Auth", await BuildAuthVmAsync("login", login: login));
        }

        if (user.Status != UserStatuses.Active)
        {
            await _cookie.SignInAsync(user, accountStatus: user.Status);
            return RedirectToAction(nameof(AccountStatus));
        }

        await _cookie.SignInAsync(user);
        return RedirectToAction("Index", "Dashboard");
    }

    /// <summary>Mở giao diện sổ tay ở chế độ đăng ký (nạp danh sách chuyên ngành động từ DB).</summary>
    [HttpGet]
    public async Task<IActionResult> Register()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Dashboard");
        return View("Auth", await BuildAuthVmAsync("register"));
    }

    /// <summary>Xử lý form đăng ký: kiểm tra trùng Email/MSSV, băm mật khẩu BCrypt trước khi lưu Session và phát mã OTP 6 số.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register([Bind(Prefix = "Register")] RegisterViewModel register)
    {
        if (!ModelState.IsValid)
            return View("Auth", await BuildAuthVmAsync("register", register: register));

        if (await _users.EmailExistsAsync(register.Email))
        {
            ModelState.AddModelError("Register.Email", $"Email {register.Email} đã được đăng ký.");
            return View("Auth", await BuildAuthVmAsync("register", register: register));
        }

        if (!string.IsNullOrWhiteSpace(register.StudentCode)
            && await _users.StudentCodeExistsAsync(register.StudentCode))
        {
            ModelState.AddModelError("Register.StudentCode", $"Mã sinh viên {register.StudentCode.Trim().ToUpperInvariant()} đã được đăng ký.");
            return View("Auth", await BuildAuthVmAsync("register", register: register));
        }

        await _otp.IssueAsync(new PendingOtp
        {
            Purpose = "register",
            Email = register.Email.Trim(),
            FullName = register.FullName.Trim(),
            Phone = register.Phone.Trim(),
            StudentCode = string.IsNullOrWhiteSpace(register.StudentCode) ? null : register.StudentCode.Trim().ToUpperInvariant(),
            MajorId = register.MajorId,
            PasswordHash = _hasher.Hash(register.Password)
        });
        return RedirectToAction(nameof(Otp));
    }

    /// <summary>Hiển thị màn hình nhập mã OTP 6 số đang chờ trong Session.</summary>
    [HttpGet]
    public IActionResult Otp()
    {
        var pending = _otp.GetCurrent();
        if (pending == null)
            return RedirectToAction(nameof(Index));
        return View(_otp.BuildViewModel(pending));
    }

    /// <summary>Xác minh mã OTP: xử lý hết hạn/sai quá 5 lần; nếu đúng thì tạo tài khoản Pending (đăng ký) hoặc mở trang đặt lại mật khẩu.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Otp(string code)
    {
        var ajax = Request.Headers["X-Requested-With"] == "XMLHttpRequest";
        var result = _otp.Verify(code);

        if (result.Status == OtpStatus.Missing)
            return ajax ? Json(new { ok = false, redirect = Url.Action(nameof(Index)) }) : RedirectToAction(nameof(Index));

        var pending = result.Pending!;
        var back = pending.Purpose == "reset" ? nameof(Forgot) : nameof(Register);

        if (result.Status == OtpStatus.Expired)
        {
            const string expired = "Mã đã hết hạn, vui lòng thử lại.";
            if (ajax) return Json(new { ok = false, message = expired, redirect = Url.Action(back) });
            TempData["AuthError"] = expired;
            return RedirectToAction(back);
        }

        if (result.Status == OtpStatus.TooManyAttempts)
        {
            const string tooMany = "Bạn đã nhập sai quá nhiều lần, vui lòng thử lại.";
            if (ajax) return Json(new { ok = false, message = tooMany, redirect = Url.Action(back) });
            TempData["AuthError"] = tooMany;
            return RedirectToAction(back);
        }

        if (result.Status == OtpStatus.Invalid)
        {
            var wrong = $"Mã không đúng. Còn {result.RemainingAttempts} lần thử.";
            if (ajax) return Json(new { ok = false, message = wrong });
            ModelState.AddModelError(string.Empty, wrong);
            return View(_otp.BuildViewModel(pending));
        }

        if (pending.Purpose == "register")
        {
            var user = new User
            {
                FullName = pending.FullName ?? "",
                Email = pending.Email,
                Phone = pending.Phone ?? "",
                StudentCode = pending.StudentCode,
                MajorId = pending.MajorId,
                Role = Roles.Student,
                Status = UserStatuses.Pending
            };
            try
            {
                await _users.CreateWithHashAsync(user, pending.PasswordHash ?? "");
            }
            catch (InvalidOperationException ex)
            {
                _otp.Clear();
                if (ajax) return Json(new { ok = false, message = ex.Message, redirect = Url.Action(nameof(Register)) });
                TempData["AuthError"] = ex.Message;
                return RedirectToAction(nameof(Register));
            }
            _otp.Clear();
            await _cookie.SignInAsync(user, accountStatus: UserStatuses.Pending);
            var waitUrl = Url.Action(nameof(AccountStatus));
            return ajax ? Json(new { ok = true, redirect = waitUrl }) : Redirect(waitUrl!);
        }

        _otp.Clear();
        _otp.MarkResetVerified(pending.Email);
        var reset = Url.Action(nameof(ResetPassword));
        return ajax ? Json(new { ok = true, redirect = reset }) : Redirect(reset!);
    }

    [HttpGet]
    public IActionResult OtpPreview()
    {
        if (!_env.IsDevelopment())
            return NotFound();
        return View("Otp", _otp.CreatePreview());
    }

    /// <summary>Gửi lại mã OTP mới sau khi hết thời gian chờ cooldown 45 giây.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResendOtp()
    {
        var pending = _otp.GetCurrent();
        if (pending == null)
            return RedirectToAction(nameof(Index));

        var wait = _otp.GetResendCooldownSeconds(pending);
        if (wait > 0)
        {
            ModelState.AddModelError(string.Empty, $"Vui lòng chờ {wait} giây trước khi gửi lại mã.");
            return View("Otp", _otp.BuildViewModel(pending));
        }

        await _otp.IssueAsync(pending);
        return RedirectToAction(nameof(Otp));
    }

    /// <summary>Mở trang quên mật khẩu.</summary>
    [HttpGet]
    public IActionResult Forgot()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction("Index", "Dashboard");
        return View(new ForgotPasswordViewModel());
    }

    /// <summary>Kiểm tra email tồn tại và gửi mã OTP phục vụ đặt lại mật khẩu.</summary>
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

        await _otp.IssueAsync(new PendingOtp { Purpose = "reset", Email = model.Email.Trim() });
        return RedirectToAction(nameof(Otp));
    }

    /// <summary>Mở trang nhập mật khẩu mới sau khi đã xác minh OTP thành công.</summary>
    [HttpGet]
    public IActionResult ResetPassword()
    {
        var email = _otp.GetVerifiedResetEmail();
        if (string.IsNullOrEmpty(email))
            return RedirectToAction(nameof(Forgot));
        ViewData["Email"] = email;
        return View(new ResetPasswordViewModel());
    }

    /// <summary>Lưu mật khẩu mới (băm BCrypt) và xóa phiên đặt lại mật khẩu.</summary>
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        var email = _otp.GetVerifiedResetEmail();
        if (string.IsNullOrEmpty(email))
            return RedirectToAction(nameof(Forgot));

        ViewData["Email"] = email;
        if (!ModelState.IsValid)
            return View(model);

        var user = await _users.GetByEmailAsync(email);
        if (user == null)
        {
            _otp.ClearResetVerified();
            TempData["AuthError"] = "Không tìm thấy tài khoản.";
            return RedirectToAction(nameof(Index));
        }

        await _users.UpdateAsync(user, model.Password);
        _otp.ClearResetVerified();
        TempData["AuthOk"] = "Đã đặt lại mật khẩu. Hãy đăng nhập bằng mật khẩu mới.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Xử lý đăng nhập Google qua Firebase: xác thực token, tạo hoặc lấy tài khoản, ép bổ sung hồ sơ nếu chưa đủ thông tin.</summary>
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
            return View("Auth", await BuildAuthVmAsync("login"));
        }

        var user = await _users.ProvisionExternalAsync(fbUser.Email, fbUser.Name);
        var needProfile = !_users.IsProfileComplete(user);
        if (needProfile)
        {
            await _cookie.SignInAsync(user, profileIncomplete: true, accountStatus: user.Status);
            return RedirectToAction("Index", "Profile");
        }

        if (user.Status != UserStatuses.Active)
        {
            await _cookie.SignInAsync(user, accountStatus: user.Status);
            return RedirectToAction(nameof(AccountStatus));
        }

        await _cookie.SignInAsync(user);
        return RedirectToAction("Index", "Dashboard");
    }

    /// <summary>Hiển thị trạng thái tài khoản chưa kích hoạt (Pending / Inactive / Rejected); nếu Admin vừa duyệt thì tự chuyển vào Dashboard.</summary>
    [Authorize]
    [HttpGet]
    public async Task<IActionResult> AccountStatus()
    {
        var email = User.FindFirstValue(ClaimTypes.Email);
        var user = string.IsNullOrEmpty(email) ? null : await _users.GetByEmailAsync(email);
        if (user == null)
        {
            await _cookie.SignOutAsync();
            return RedirectToAction(nameof(Index));
        }

        if (user.Status == UserStatuses.Active)
        {
            var needProfile = !_users.IsProfileComplete(user) && User.HasClaim("profile_incomplete", "true");
            await _cookie.SignInAsync(user, profileIncomplete: needProfile);
            return needProfile
                ? RedirectToAction("Index", "Profile")
                : RedirectToAction("Index", "Dashboard");
        }

        ViewData["Status"] = user.Status;
        ViewData["FullName"] = user.FullName;
        ViewData["Email"] = user.Email;
        return View();
    }

    /// <summary>Đăng xuất, xóa Cookie phiên hiện tại và quay về trang đăng nhập.</summary>
    public async Task<IActionResult> Logout()
    {
        await _cookie.SignOutAsync();
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Hiển thị trang báo từ chối truy cập khi người dùng không đủ quyền.</summary>
    public IActionResult Denied() => View();
}
