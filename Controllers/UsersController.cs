using System.Security.Claims;
using HSquare.Web.Data;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>User credentials management – Admin only.</summary>
[Authorize(Roles = Roles.Admin)]
public class UsersController : Controller
{
    private readonly AppDbContext _db;
    public UsersController(AppDbContext db) { _db = db; }

    private int CurrentUserId => int.Parse(User.FindFirst(ClaimTypes.NameIdentifier).Value);

    public async Task<IActionResult> Index() =>
        View(await _db.AppUsers.AsNoTracking().OrderBy(u => u.UserName).ToListAsync());

    [HttpGet]
    public IActionResult Create() => View("Edit", new UserFormVm { Role = Roles.Broker, IsActive = true });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(UserFormVm vm)
    {
        vm.UserName = vm.UserName?.Trim();
        if (string.IsNullOrWhiteSpace(vm.Password) || vm.Password.Length < 8)
            ModelState.AddModelError(nameof(vm.Password), "Password must be at least 8 characters.");
        if (!string.IsNullOrEmpty(vm.UserName) && await _db.AppUsers.AnyAsync(u => u.UserName == vm.UserName))
            ModelState.AddModelError(nameof(vm.UserName), "This user name already exists.");
        if (!Roles.All.Contains(vm.Role))
            ModelState.AddModelError(nameof(vm.Role), "Select a valid role.");
        if (!ModelState.IsValid) return View("Edit", vm);

        _db.AppUsers.Add(new AppUser
        {
            UserName = vm.UserName,
            FullName = vm.FullName,
            Role = vm.Role,
            IsActive = vm.IsActive,
            PasswordHash = PasswordService.Hash(vm.Password)
        });
        await _db.SaveChangesAsync();
        TempData["Message"] = "User created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var u = await _db.AppUsers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (u == null) return NotFound();
        return View(new UserFormVm { Id = u.Id, UserName = u.UserName, FullName = u.FullName, Role = u.Role, IsActive = u.IsActive });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, UserFormVm vm)
    {
        var u = await _db.AppUsers.FirstOrDefaultAsync(x => x.Id == id);
        if (u == null) return NotFound();
        vm.Id = id;
        vm.UserName = u.UserName;            // user name is fixed after creation

        if (!Roles.All.Contains(vm.Role))
            ModelState.AddModelError(nameof(vm.Role), "Select a valid role.");
        if (!string.IsNullOrEmpty(vm.Password) && vm.Password.Length < 8)
            ModelState.AddModelError(nameof(vm.Password), "Password must be at least 8 characters.");

        var losesAdmin = u.Role == Roles.Admin && u.IsActive && (vm.Role != Roles.Admin || !vm.IsActive);
        if (losesAdmin && !await _db.AppUsers.AnyAsync(x => x.Id != id && x.Role == Roles.Admin && x.IsActive))
            ModelState.AddModelError("", "At least one active Admin is required.");
        if (id == CurrentUserId && !vm.IsActive)
            ModelState.AddModelError(nameof(vm.IsActive), "You cannot deactivate your own account.");

        if (!ModelState.IsValid) return View(vm);

        u.FullName = vm.FullName;
        u.Role = vm.Role;
        u.IsActive = vm.IsActive;
        if (!string.IsNullOrEmpty(vm.Password)) u.PasswordHash = PasswordService.Hash(vm.Password);
        await _db.SaveChangesAsync();
        TempData["Message"] = "User updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var u = await _db.AppUsers.FirstOrDefaultAsync(x => x.Id == id);
        if (u == null) return RedirectToAction(nameof(Index));
        if (id == CurrentUserId) { TempData["Error"] = "You cannot delete your own account."; return RedirectToAction(nameof(Index)); }
        if (u.Role == Roles.Admin && u.IsActive && !await _db.AppUsers.AnyAsync(x => x.Id != id && x.Role == Roles.Admin && x.IsActive))
        { TempData["Error"] = "At least one active Admin is required."; return RedirectToAction(nameof(Index)); }

        _db.AppUsers.Remove(u);
        await _db.SaveChangesAsync();
        TempData["Message"] = "User deleted.";
        return RedirectToAction(nameof(Index));
    }
}
