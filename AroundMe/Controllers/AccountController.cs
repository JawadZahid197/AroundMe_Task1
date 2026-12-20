using AroundMe.Services;
using AroundMe.Models;
using AroundMe.Repositories;
using AroundMe.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace AroundMe.Controllers;

[Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("accounts")]
[AutoValidateAntiforgeryToken]
public class AccountController : Controller
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly AccountMail _mail;
    private readonly PlaceUpdates _updates;
    private readonly ILegacyUserRepository _legacyUsers;

    public AccountController(UserManager<ApplicationUser> users,
        SignInManager<ApplicationUser> signIn, ILegacyUserRepository legacyUsers, PlaceUpdates updates, AccountMail mail)
    {
        _mail = mail;
        _updates = updates;
        _users = users;
        _signIn = signIn;
        _legacyUsers = legacyUsers;
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Register()
    {
        return View(new RegisterViewModel());
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (await _legacyUsers.FindByEmailAsync(model.Email.Trim()) != null)
        {
            ModelState.AddModelError("", "This email is already registered.");
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.Username.Trim(),
            Email = model.Email.Trim(),
            FullName = model.FullName.Trim(),
            City = model.City?.Trim()
        };

        var result = await _users.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError("", error.Description);
            }
            return View(model);
        }

        try
        {
            await _legacyUsers.CreateAsync(user.FullName, user.UserName!, user.Email!, async id =>
            {
                user.LegacyUserId = id;
                var update = await _users.UpdateAsync(user);
                if (!update.Succeeded)
                    throw new InvalidOperationException("Could not link the legacy profile.");
            });
        }
        catch (Exception)
        {
            await _users.DeleteAsync(user);
            ModelState.AddModelError("", "Registration failed. Try another username or contact support.");
            return View(model);
        }

        if (_mail.Enabled)
        {
            await _mail.SendAsync(user, true);
            TempData["Message"] = "Check your email and confirm your address before signing in. You can request another link below.";
            return RedirectToAction(nameof(Login));
        }
        await _updates.PublishAsync(null, "member");
        await _signIn.SignInAsync(user, isPersistent: false);
        return RedirectToAction("Index", "Home");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var user = await _users.FindByEmailAsync(model.Email.Trim());
        if (user?.LegacyUserId == null)
        {
            ModelState.AddModelError("", "Invalid login. After 5 failed attempts, wait 5 minutes before trying again.");
            return View(model);
        }

        // Existing hosted accounts with older passwords must upgrade through verified email.
        if (_mail.Enabled && !System.Text.RegularExpressions.Regex.IsMatch(
            model.Password, "^" + NewPasswordModel.Pattern + "$"))
        {
            var verified = await _signIn.CheckPasswordSignInAsync(user, model.Password, true);
            if (verified.Succeeded)
            {
                await _mail.SendAsync(user, false);
                TempData["Message"] = "Update your password before signing in. Check your email for the reset link.";
                return RedirectToAction(nameof(Login));
            }
            ModelState.AddModelError("", "Invalid login. After 5 failed attempts, wait 5 minutes before trying again.");
            return View(model);
        }
        var result = await _signIn.PasswordSignInAsync(user, model.Password, model.RememberMe, true);
        if (!result.Succeeded)
        {
            ModelState.AddModelError("", "Invalid login. After 5 failed attempts, wait 5 minutes before trying again.");
            return View(model);
        }

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return LocalRedirect(model.ReturnUrl);
        }

        return RedirectToAction("Index", "Home");
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Recover(bool confirm = false)
    {
        if (!_mail.Enabled) return NotFound();
        ViewBag.Confirm = confirm;
        return View(new EmailRequest());
    }

    [HttpPost]
    public async Task<IActionResult> Recover(EmailRequest request, bool confirm = false)
    {
        if (!_mail.Enabled) return NotFound();
        ViewBag.Confirm = confirm;
        if (!ModelState.IsValid) return View(request);
        var user = await _users.FindByEmailAsync(request.Email.Trim());
        if (user != null && user.EmailConfirmed != confirm)
            await _mail.SendAsync(user, confirm);
        TempData["Message"] = "If the account is eligible, a link will arrive by email. Check your spam folder too.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public async Task<IActionResult> Confirm(string id, string code)
    {
        if (!_mail.Enabled || !ModelState.IsValid) return BadRequest();
        var user = await _users.FindByIdAsync(id);
        var confirmed = user != null && (await _users.ConfirmEmailAsync(user, code)).Succeeded;
        if (confirmed) await _updates.PublishAsync(null, "member");
        TempData["Message"] = confirmed
            ? "Email confirmed. Sign in to continue." : "Invalid or expired confirmation link. Request another below.";
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    public IActionResult Reset(string id, string code)
    {
        if (!_mail.Enabled || !ModelState.IsValid) return BadRequest();
        return View(new ResetModel { Id = id, Code = code });
    }

    [HttpPost]
    public async Task<IActionResult> Reset(ResetModel model)
    {
        if (!_mail.Enabled) return NotFound();
        if (!ModelState.IsValid) return View(model);
        var user = await _users.FindByIdAsync(model.Id);
        if (user?.EmailConfirmed != true || !(await _users.ResetPasswordAsync(user, model.Code, model.Password)).Succeeded)
        {
            ModelState.AddModelError("", "Invalid or expired link. Request a new password reset.");
            return View(model);
        }
        await _users.SetLockoutEndDateAsync(user, null);
        await _users.ResetAccessFailedCountAsync(user);
        await _signIn.SignOutAsync();
        TempData["Message"] = "Password updated. Sign in with your new password.";
        return RedirectToAction(nameof(Login));
    }
}
