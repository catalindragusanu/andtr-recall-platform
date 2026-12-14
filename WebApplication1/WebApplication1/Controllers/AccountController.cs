using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using WebApplication1.Models;
using WebApplication1.Models.ViewModels;
using WebApplication1.Services;
using IdentitySignInResult = Microsoft.AspNetCore.Identity.SignInResult;

namespace WebApplication1.Controllers;

/// <summary>
/// Log in, log out and employee self-registration (US-01, US-02, US-03).
/// </summary>
public class AccountController(
    ICurrentActor actors, UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn) : AppController(actors)
{
    // ---------- log in / log out ----------

    [HttpGet, AllowAnonymous]
    public IActionResult Login(string? returnUrl = null) =>
        User.Identity?.IsAuthenticated == true ? RedirectToAction("Index", "Home") : View(new LoginViewModel { ReturnUrl = returnUrl });

    /// <summary>Checks the password with lockout enabled and only follows local return URLs.</summary>
    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Login(LoginViewModel m)
    {
        if (!ModelState.IsValid) return View(m);
        var user = await users.FindByEmailAsync(m.Email.Trim());
        var result = user is null
            ? IdentitySignInResult.Failed
            : await signIn.PasswordSignInAsync(user, m.Password, m.RememberMe, lockoutOnFailure: true);
        if (result.IsLockedOut) { ModelState.AddModelError("", "Too many failed attempts. Try again in a few minutes."); return View(m); }
        if (!result.Succeeded) { ModelState.AddModelError("", "Invalid email or password."); return View(m); }
        if (!string.IsNullOrEmpty(m.ReturnUrl) && Url.IsLocalUrl(m.ReturnUrl)) return LocalRedirect(m.ReturnUrl);
        return RedirectToAction("Index", "Home");
    }

    [HttpPost, Authorize]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        TempData["Success"] = "You have been signed out.";
        return RedirectToAction(nameof(Login));
    }

    // ---------- employee registration ----------

    /// <summary>Employee self-registration. Creates a role-less account; privileges require approval (US-03).</summary>
    [HttpGet, AllowAnonymous]
    public IActionResult Register() =>
        User.Identity?.IsAuthenticated == true ? RedirectToAction("Index", "Home") : View(new RegisterViewModel());

    [HttpPost, AllowAnonymous]
    public async Task<IActionResult> Register(RegisterViewModel m)
    {
        if (!ModelState.IsValid) return View(m);
        var user = new ApplicationUser { UserName = m.Email.Trim(), Email = m.Email.Trim(), DisplayName = m.DisplayName.Trim(), EmployeeRequested = true };
        var result = await users.CreateAsync(user, m.Password);
        if (!result.Succeeded)
        {
            AddIdentityErrors(result);
            return View(m);
        }
        // Deliberately NO role: an approved employee must grant it.
        await signIn.SignInAsync(user, false);
        return RedirectToAction(nameof(Pending));
    }

    /// <summary>Shown to a registered account that has not been approved yet.</summary>
    [Authorize]
    public async Task<IActionResult> Pending()
    {
        if (await ActorAsync() is not null) return RedirectToAction("Index", "Home");
        return View();
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();
}
