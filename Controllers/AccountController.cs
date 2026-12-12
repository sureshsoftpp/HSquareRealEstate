using System.Security.Claims;
using HSquare.Web.Data;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

public class AccountController : Controller
{
    private readonly AppDbContext _db;
    public AccountController(AppDbContext db) { _db = db; }

    [AllowAnonymous, HttpGet]
    public IActionResult Login(string returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return User.IsInRole("Broker") ? RedirectToAction("Index", "BrokerPortal") : RedirectToAction("Select", "Layouts");
        ViewBag.ReturnUrl = returnUrl;
        return View();
    }

    [AllowAnonymous, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(string userName, string password, string returnUrl = null)
    {
        userName = userName?.Trim();
        var user = string.IsNullOrEmpty(userName) ? null : await _db.AppUsers.FirstOrDefaultAsync(u => u.UserName == userName);

        if (user == null || !user.IsActive || !PasswordService.Verify(user.PasswordHash, password))
        {
            await Task.Delay(500);   // slows down password guessing
            ViewBag.Error = "Invalid user name or password.";
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        int? brokerId = null;
        if (user.Role == "Broker")
        {
            var broker = await _db.Brokers.AsNoTracking().FirstOrDefaultAsync(b => b.AppUserId == user.Id && b.IsActive);
            if (broker == null) { ViewBag.Error = "Agent profile is not active or linked to this login."; return View(); }
            brokerId = broker.Id;
        }
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName),
            new Claim(ClaimTypes.Role, user.Role),
            new Claim("FullName", user.FullName ?? user.UserName)
        };
        if (brokerId.HasValue) claims.Add(new Claim("BrokerId", brokerId.Value.ToString()));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme));
        await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

        // Every login starts without a layout: Admin / Accountant always go to the Layout Selection page first.
        HttpContext.Session.Clear();
        if (user.Role != "Broker") return RedirectToAction("Select", "Layouts");
        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)) return LocalRedirect(returnUrl);
        return RedirectToAction("Index", "BrokerPortal");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        HttpContext.Session.Clear();
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    [HttpGet]
    public IActionResult ChangePassword() => View(new ChangePasswordVm());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(ChangePasswordVm vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var id = int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);
        var user = await _db.AppUsers.FirstOrDefaultAsync(u => u.Id == id);
        if (user == null || !PasswordService.Verify(user.PasswordHash, vm.CurrentPassword))
        {
            ModelState.AddModelError(nameof(vm.CurrentPassword), "Current password is incorrect.");
            return View(vm);
        }
        user.PasswordHash = PasswordService.Hash(vm.NewPassword);
        await _db.SaveChangesAsync();
        TempData["Message"] = "Password changed.";
        return RedirectToAction("Index", "Home");
    }
}
