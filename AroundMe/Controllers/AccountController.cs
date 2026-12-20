using AroundMe.Services;
using Microsoft.AspNetCore.RateLimiting;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using AroundMe.Models;
using AroundMe.Repositories;
using AroundMe.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace AroundMe.Controllers;

public class AccountController : Controller
{
    private readonly SignupMail _mail;
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly ILegacyUserRepository _legacyUsers;

    public AccountController(UserManager<ApplicationUser> users,
        SignInManager<ApplicationUser> signIn, ILegacyUserRepository legacyUsers, SignupMail mail)
    {
        _mail = mail;
        _users = users;
        _signIn = signIn;
        _legacyUsers = legacyUsers;
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Register()
    {
        return View("StartSignup", new EmailSignup());
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken, EnableRateLimiting("signup-mail")]
    public async Task<IActionResult> SendConfirmation(EmailSignup model)
    {
        if (!ModelState.IsValid) return View("StartSignup", model);
        if (_mail.Preview && (HttpContext.Connection.RemoteIpAddress is not { } ip || !System.Net.IPAddress.IsLoopback(ip))) return Forbid();
        var email = model.Email.Trim();
        if (!System.Net.Mail.MailAddress.TryCreate(email, out var parsed) ||
            parsed.Address != email || !parsed.Host.Contains('.'))
        {
            ModelState.AddModelError(nameof(model.Email), "Enter a complete email address.");
            return View("StartSignup", model);
        }
        if (await _users.FindByEmailAsync(email) == null &&
            await _legacyUsers.FindByEmailAsync(email) == null && !await _mail.SendAsync(email))
        {
            ModelState.AddModelError("", "Could not send a code. Please try again later.");
            return View("StartSignup", model);
        }
        return View("ConfirmEmail", new EmailCode { Email = email });
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult VerifyEmail(EmailCode model)
    {
        if (!ModelState.IsValid) return View("ConfirmEmail", model);
        var ticket = _mail.Verify(model.Email, model.Code);
        if (ticket == null)
        {
            ModelState.AddModelError("", "Invalid or expired code. After five incorrect attempts, request a new code.");
            return View("ConfirmEmail", model);
        }
        ModelState.Clear();
        return View("Register", new RegisterViewModel { Email = model.Email.Trim(), Ticket = ticket });
    }

    [HttpPost, AllowAnonymous, ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        if (!_mail.IsVerified(model.Ticket, model.Email))
        {
            ModelState.Clear();
            ModelState.AddModelError("", "Verify your email to continue. Your session may have expired.");
            return View("StartSignup", new EmailSignup());
        }
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (await _legacyUsers.FindByEmailAsync(model.Email.Trim()) != null)
        {
            ModelState.AddModelError("", "This email is already registered. Please sign in.");
            return View(model);
        }

        var user = new ApplicationUser
        {
            UserName = model.Username.Trim(),
            Email = model.Email.Trim(),
            EmailConfirmed = true,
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
            user.LegacyUserId = await _legacyUsers.CreateAsync(user.FullName,
                user.UserName!, user.Email!);
            var update = await _users.UpdateAsync(user);
            if (!update.Succeeded)
            {
                throw new InvalidOperationException("Could not link the legacy profile.");
            }
        }
        catch (Exception)
        {
            await _users.DeleteAsync(user);
            ModelState.AddModelError("", "Could not create the linked profile. Check the database.");
            return View(model);
        }

        _mail.Complete(model.Ticket);
        await _signIn.SignInAsync(user, isPersistent: false);
        return RedirectToAction("Index", "Home");
    }

    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null, bool googleFailed = false)
    {
        if (googleFailed) ModelState.AddModelError("", "Google sign-in was cancelled or failed. Please try again.");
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
        if (user == null)
        {
            ModelState.AddModelError("", "Invalid email or password.");
            return View(model);
        }

        var result = await _signIn.PasswordSignInAsync(user, model.Password, false, true);
        if (!result.Succeeded)
        {
            ModelState.AddModelError("", "Invalid email or password.");
            return View(model);
        }

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
        {
            return LocalRedirect(model.ReturnUrl);
        }

        return RedirectToAction("Index", "Home");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Google(string? returnUrl)
    {
        if (!(await _signIn.GetExternalAuthenticationSchemesAsync()).Any(p => p.Name == "Google"))
            return NotFound();

        var linkId = _users.GetUserId(User);
        var callback = Url.Action(nameof(GoogleCallback), new { returnUrl, linking = linkId != null });
        return Challenge(_signIn.ConfigureExternalAuthenticationProperties("Google", callback, linkId), "Google");
    }

    [HttpGet]
    public async Task<IActionResult> GoogleCallback(string? returnUrl, bool linking = false)
    {
        var current = await _users.GetUserAsync(User);
        if (linking != (current != null)) return BadRequest();
        var info = await _signIn.GetExternalLoginInfoAsync(current?.Id);
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        var email = info?.Principal.FindFirstValue(ClaimTypes.Email);
        if (info == null || info.LoginProvider != "Google" || string.IsNullOrWhiteSpace(email) ||
            email.Length > 100 || !info.Principal.HasClaim("google_verified", "true"))
            return RedirectToAction(nameof(Login), new { googleFailed = true });

        if (current != null)
        {
            var linked = string.Equals(current.Email, email, StringComparison.OrdinalIgnoreCase)
                && (await _users.AddLoginAsync(current, info)).Succeeded;
            TempData["GoogleStatus"] = linked ? "Google account connected." :
                "Use the Google account with your registered email. It may already be connected.";
            return RedirectToAction("Mine", "Places");
        }

        if (await _users.FindByLoginAsync(info.LoginProvider, info.ProviderKey) == null)
        {
            // Matching email alone never grants access to an existing password account.
            if (await _users.FindByEmailAsync(email) != null || await _legacyUsers.FindByEmailAsync(email) != null)
            {
                TempData["GoogleStatus"] = "Sign in with your password first, then connect Google from My places.";
                return RedirectToAction(nameof(Login));
            }
            var name = info.Principal.FindFirstValue(ClaimTypes.Name)?.Trim();
            var account = new ApplicationUser
            {
                UserName = "member_" + Guid.NewGuid().ToString("N")[..12],
                FullName = string.IsNullOrWhiteSpace(name) ? "Member" : name[..Math.Min(name.Length,100)],
                Email = email, EmailConfirmed = true
            };
            if (!(await _users.CreateAsync(account)).Succeeded)
                return RedirectToAction(nameof(Login), new { googleFailed = true });
            try
            {
                if (!(await _users.AddLoginAsync(account, info)).Succeeded)
                    throw new InvalidOperationException("Provider link failed.");
                account.LegacyUserId = await _legacyUsers.CreateAsync(account.FullName, account.UserName, email);
                if (!(await _users.UpdateAsync(account)).Succeeded)
                    throw new InvalidOperationException("Member link failed.");
            }
            catch
            {
                await _users.DeleteAsync(account);
                return RedirectToAction(nameof(Login), new { googleFailed = true });
            }
        }
        var result = await _signIn.ExternalLoginSignInAsync(info.LoginProvider, info.ProviderKey, false);
        if (!result.Succeeded) return RedirectToAction(nameof(Login), new { googleFailed = true });
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl!) : RedirectToAction("Index", "Home");
    }

    [HttpPost, Authorize, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        HttpContext.Session.Clear();
        return RedirectToAction("Index", "Home");
    }
}
