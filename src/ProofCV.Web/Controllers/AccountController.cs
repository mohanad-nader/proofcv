using System.Text;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;

namespace ProofCV.Web.Controllers;

// ======[ AccountController ]=========  registration, login, email confirmation, password reset, settings
[Route("account")]
public sealed class AccountController(
    UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn, IProfileService profiles,
    IEmailSender email, IAuditLogger audit, IClock clock, IConfiguration cfg, ILogger<AccountController> log) : Controller
{
    private const string Neutral = "If that address belongs to an account, we sent an email with the next steps.";
    private string BaseUrl => (cfg["App:PublicBaseUrl"] is { Length: > 0 } b ? b : $"{Request.Scheme}://{Request.Host}").TrimEnd('/');
    private static string Enc(string t) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(t));
    private static string? Dec(string? t) { try { return t is null ? null : Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(t)); } catch (FormatException) { return null; } }
    private static string Norm(string e) => e.Trim().ToLowerInvariant();

    // ======[ Register ]=========
    [AllowAnonymous, HttpGet("register")] public IActionResult Register() => View(new RegisterVm());

    [AllowAnonymous, HttpPost("register"), EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Register(RegisterVm vm)
    {
        if (vm.AccountType is not (RoleNames.Candidate or RoleNames.Recruiter)) ModelState.AddModelError(nameof(vm.AccountType), "Choose Candidate or Recruiter.");
        if (!ModelState.IsValid) return View(vm);

        var addr = Norm(vm.Email);
        var user = new ApplicationUser { UserName = addr, Email = addr, DisplayName = vm.DisplayName.Trim(), Status = AccountStatus.Active };
        var created = await users.CreateAsync(user, vm.Password);
        if (!created.Succeeded)
        {
            foreach (var e in created.Errors)
                ModelState.AddModelError(string.Empty, e.Code.StartsWith("Duplicate", StringComparison.Ordinal)
                    ? "We could not create the account. If you already registered, sign in or reset your password." : e.Description);
            return View(vm);
        }
        await users.AddToRoleAsync(user, vm.AccountType);
        try { await profiles.EnsureProfileAsync(user.Id, user.DisplayName); }
        catch (Exception ex) { log.LogError(ex, "EnsureProfileAsync failed for a new user"); }     // registration must not fail because of D

        await SendConfirmationAsync(user);
        await audit.LogAsync(AuditActions.UserRegistered, "User", user.Id.ToString(), new { role = vm.AccountType }, actorOverride: user.Id);
        return RedirectToAction(nameof(CheckEmail));
    }

    private async Task SendConfirmationAsync(ApplicationUser user)
    {
        var token = await users.GenerateEmailConfirmationTokenAsync(user);
        var link = $"{BaseUrl}/account/confirm-email?userId={user.Id}&token={Enc(token)}";
        await email.EnqueueAsync(new EmailMessage(user.Email!, user.DisplayName, "confirm-email",
            new Dictionary<string, string> { ["DisplayName"] = user.DisplayName, ["Link"] = link }));
    }

    [AllowAnonymous, HttpGet("check-email")] public IActionResult CheckEmail() => View();

    // ======[ Login / logout ]=========
    [AllowAnonymous, HttpGet("login")] public IActionResult Login(string? returnUrl) => View(new LoginVm { ReturnUrl = returnUrl });

    [AllowAnonymous, HttpPost("login"), EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> Login(LoginVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var user = await users.FindByEmailAsync(Norm(vm.Email));
        if (user is null || user.Status != AccountStatus.Active) return Invalid(vm);

        var result = await signIn.PasswordSignInAsync(user, vm.Password, vm.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            user.LastLoginAt = clock.UtcNow; await users.UpdateAsync(user);
            return !string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl) ? LocalRedirect(vm.ReturnUrl) : Redirect("/workspace");
        }
        if (result.IsLockedOut) return RedirectToAction(nameof(Lockout));
        if (result.IsNotAllowed) { vm.ShowResend = true; ModelState.AddModelError(string.Empty, "Please confirm your email address before signing in."); return View(vm); }
        return Invalid(vm);
    }

    private IActionResult Invalid(LoginVm vm) { ModelState.AddModelError(string.Empty, "Invalid email or password."); return View(vm); }

    [Authorize, HttpPost("logout")] public async Task<IActionResult> Logout() { await signIn.SignOutAsync(); return Redirect("/"); }

    // ======[ Email confirmation ]=========
    [AllowAnonymous, HttpGet("confirm-email")]
    public async Task<IActionResult> ConfirmEmail(string? userId, string? token)
    {
        var user = userId is null
            ? null
            : await users.FindByIdAsync(userId);

        if (user is null)
        {
            log.LogWarning(
                "Email confirmation failed: user not found. UserId: {UserId}",
                userId);

            return View(false);
        }

        var raw = Dec(token);

        if (raw is null)
        {
            log.LogWarning(
                "Email confirmation failed: token decoding failed.");

            return View(false);
        }

        var result = await users.ConfirmEmailAsync(user, raw);

        if (!result.Succeeded)
        {
            log.LogWarning(
                "Email confirmation failed for {UserId}. Errors: {Errors}",
                user.Id,
                string.Join(", ", result.Errors.Select(e => e.Code)));
        }
        else
        {
            log.LogInformation(
                "Email confirmed successfully for {UserId}",
                user.Id);
        }

        return View(result.Succeeded);
    }

    [AllowAnonymous, HttpGet("resend-confirmation")] public IActionResult ResendConfirmation() => View(new EmailOnlyVm());

    [AllowAnonymous, HttpPost("resend-confirmation"), EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> ResendConfirmation(EmailOnlyVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var user = await users.FindByEmailAsync(Norm(vm.Email));
        if (user is { EmailConfirmed: false, Status: AccountStatus.Active }) await SendConfirmationAsync(user);
        vm.Sent = true; return View(vm);                                   // same answer whether or not the account exists
    }

    // ======[ Password reset ]=========
    [AllowAnonymous, HttpGet("forgot-password")] public IActionResult ForgotPassword() => View(new EmailOnlyVm());

    [AllowAnonymous, HttpPost("forgot-password"), EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> ForgotPassword(EmailOnlyVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var user = await users.FindByEmailAsync(Norm(vm.Email));
        if (user is { EmailConfirmed: true, Status: AccountStatus.Active })
        {
            var token = await users.GeneratePasswordResetTokenAsync(user);
            var link = $"{BaseUrl}/account/reset-password?email={Uri.EscapeDataString(user.Email!)}&token={Enc(token)}";
            await email.EnqueueAsync(new EmailMessage(user.Email!, user.DisplayName, "password-reset",
                new Dictionary<string, string> { ["DisplayName"] = user.DisplayName, ["Link"] = link }));
        }
        vm.Sent = true; return View(vm);
    }

    [AllowAnonymous, HttpGet("reset-password")]
    public IActionResult ResetPassword(string? email, string? token) => View(new ResetPasswordVm { Email = email ?? "", Token = token ?? "" });

    [AllowAnonymous, HttpPost("reset-password"), EnableRateLimiting(RateLimitPolicies.Auth)]
    public async Task<IActionResult> ResetPassword(ResetPasswordVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var user = await users.FindByEmailAsync(Norm(vm.Email));
        var raw = Dec(vm.Token);
        var res = user is null || raw is null ? null : await users.ResetPasswordAsync(user, raw, vm.Password);
        if (res is { Succeeded: true }) { TempData["flash.success"] = "Your password was changed. You can sign in now."; return RedirectToAction(nameof(Login)); }
        ModelState.AddModelError(string.Empty, "This reset link is invalid or expired, or the password is too weak.");
        return View(vm);
    }

    [AllowAnonymous, HttpGet("access-denied")] public IActionResult AccessDenied() => View();
    [AllowAnonymous, HttpGet("lockout")] public IActionResult Lockout() => View();

    // ======[ Settings ]=========
    [Authorize, HttpGet("settings")]
    public async Task<IActionResult> Settings()
    {
        var u = await users.GetUserAsync(User);
        return u is null ? Forbid() : View(new SettingsVm { Email = u.Email ?? "", DisplayName = u.DisplayName, EmailNotificationsEnabled = u.EmailNotificationsEnabled });
    }

    [Authorize, HttpPost("settings/profile")]
    public async Task<IActionResult> UpdateProfile(SettingsVm vm)
    {
        if (!ModelState.IsValid) return View(nameof(Settings), vm);
        var u = await users.GetUserAsync(User); if (u is null) return Forbid();
        u.DisplayName = vm.DisplayName.Trim(); u.EmailNotificationsEnabled = vm.EmailNotificationsEnabled;
        await users.UpdateAsync(u);
        await signIn.RefreshSignInAsync(u);                    // display_name claim refresh
        TempData["flash.success"] = "Settings saved.";
        return RedirectToAction(nameof(Settings));
    }

    [Authorize, HttpPost("settings/password")]
    public async Task<IActionResult> ChangePassword(ChangePasswordVm vm)
    {
        var u = await users.GetUserAsync(User); if (u is null) return Forbid();
        if (!ModelState.IsValid) { TempData["flash.error"] = "Check the password fields and try again."; return RedirectToAction(nameof(Settings)); }
        var res = await users.ChangePasswordAsync(u, vm.CurrentPassword, vm.NewPassword);
        if (!res.Succeeded) { TempData["flash.error"] = "The current password is wrong or the new password is too weak."; return RedirectToAction(nameof(Settings)); }
        await signIn.RefreshSignInAsync(u);
        await audit.LogAsync(AuditActions.PasswordChanged, "User", u.Id.ToString());
        TempData["flash.success"] = "Password changed.";
        return RedirectToAction(nameof(Settings));
    }
}
