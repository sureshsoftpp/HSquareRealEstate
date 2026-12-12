using HSquare.Web.Data;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>Broker Master (Admin only): common to all layouts.</summary>
[Authorize(Roles = Roles.Admin)]
public class BrokersController : Controller
{
    private readonly AppDbContext db;
    public BrokersController(AppDbContext d) { db = d; }

    public async Task<IActionResult> Index() =>
        View(await db.Brokers.AsNoTracking().Include(b => b.AppUser).OrderBy(b => b.Name).ToListAsync());

    /// <summary>Agent name and mobile number are each unique (inactive agents included).</summary>
    private async Task CheckUnique(int id, Broker b)
    {
        var all = await db.Brokers.AsNoTracking().OrderBy(x => x.Id).Select(x => new Contact(x.Id, x.Name, x.Mobile)).ToListAsync();
        if (UniqueContact.SameName(all, id, b.Name) != null)
            ModelState.AddModelError(nameof(b.Name), "This agent name already exists. Use the existing record, or add an initial or place to the name.");
        var sameMobile = UniqueContact.SameMobile(all, id, b.Mobile);
        if (sameMobile != null) ModelState.AddModelError(nameof(b.Mobile), $"This mobile number is already used by agent {sameMobile.Name}.");
    }

    [HttpGet]
    public IActionResult Create() => View("Edit", new Broker());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Broker b, string userName, string password)
    {
        userName = userName?.Trim();
        if (string.IsNullOrEmpty(userName) || string.IsNullOrWhiteSpace(password)) ModelState.AddModelError("", "Agent login username and password are required.");
        else if (password.Length < 8) ModelState.AddModelError("", "Password must be at least 8 characters.");
        else if (await db.AppUsers.AnyAsync(u => u.UserName == userName)) ModelState.AddModelError("", "Username already exists.");
        await CheckUnique(0, b);
        if (!ModelState.IsValid) return View("Edit", b);

        b.Id = 0;
        b.AppUser = new AppUser { UserName = userName, FullName = b.Name, PasswordHash = PasswordService.Hash(password), Role = Roles.Broker, IsActive = true, CreatedOn = DateTime.Now };
        db.Brokers.Add(b);
        await db.SaveChangesAsync();
        TempData["Message"] = "Agent saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var b = await db.Brokers.Include(x => x.AppUser).FirstOrDefaultAsync(x => x.Id == id);
        return b == null ? NotFound() : View(b);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Broker b, string newPassword)
    {
        var old = await db.Brokers.Include(x => x.AppUser).FirstOrDefaultAsync(x => x.Id == id);
        if (old == null) return NotFound();
        if (!string.IsNullOrWhiteSpace(newPassword) && newPassword.Length < 8) ModelState.AddModelError("", "New password must be at least 8 characters.");
        await CheckUnique(id, b);

        old.Name = b.Name; old.Mobile = b.Mobile; old.Email = b.Email; old.Address = b.Address; old.IsActive = b.IsActive;
        if (!ModelState.IsValid) return View(old);

        if (old.AppUser != null && !string.IsNullOrWhiteSpace(newPassword))
        {
            old.AppUser.PasswordHash = PasswordService.Hash(newPassword);
            old.AppUser.FullName = old.Name;
        }
        await db.SaveChangesAsync();
        TempData["Message"] = "Agent saved.";
        return RedirectToAction(nameof(Index));
    }
}
