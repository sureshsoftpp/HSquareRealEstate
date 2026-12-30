using System.Linq.Expressions;
using HSquare.Web.Data;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>Generic list / create / edit / delete used by every master and ledger screen.</summary>
public abstract class CrudController<T> : Controller where T : class, IEntity, new()
{
    protected readonly AppDbContext Db;
    protected CrudController(AppDbContext db) { Db = db; }

    protected DbSet<T> Set => Db.Set<T>();

    protected int? SelectedLayoutId => int.TryParse(HttpContext.Session.GetString("LayoutId"), out var id) ? id : null;
    protected virtual IQueryable<T> Query()
    {
        IQueryable<T> q = Set.AsNoTracking();
        if (typeof(T).GetProperty("LayoutId") != null && SelectedLayoutId.HasValue)
            q = q.Where(x => EF.Property<int>(x, "LayoutId") == SelectedLayoutId.Value);
        return q.OrderByDescending(x => x.Id);
    }
    protected virtual Task LoadLookups(T model) => Task.CompletedTask;
    protected virtual Task BeforeSave(T model)
    {
        if (typeof(T).GetProperty("LayoutId") != null && SelectedLayoutId.HasValue)
            typeof(T).GetProperty("LayoutId").SetValue(model, SelectedLayoutId.Value);
        return Task.CompletedTask;
    }
    protected virtual Task<bool> Validate(T model) => Task.FromResult(true);
    /// <summary>The save after BeforeSave failed: undo what BeforeSave did outside the database (e.g. stored files).</summary>
    protected virtual Task SaveFailed(T model) => Task.CompletedTask;

    /// <summary>Row-level permission hook (action = "Edit" or "Delete").</summary>
    protected virtual async Task<bool> CanAccess(int id, string action)
    {
        if (LayoutRequired && SelectedLayoutId.HasValue)
            return await Set.AsNoTracking().AnyAsync(x => x.Id == id && EF.Property<int>(x, "LayoutId") == SelectedLayoutId.Value);
        return true;
    }

    private bool LayoutRequired => typeof(T).GetProperty("LayoutId") != null;
    private IActionResult LayoutRedirect() => RedirectToAction("Select", "Layouts");
    public virtual async Task<IActionResult> Index()
    {
        if (LayoutRequired && !SelectedLayoutId.HasValue) return LayoutRedirect();
        return View(await Query().ToListAsync());
    }

    [HttpGet]
    public virtual async Task<IActionResult> Create()
    {
        if (LayoutRequired && !SelectedLayoutId.HasValue) return LayoutRedirect();
        var model = new T();
        // Prefill from the link, e.g. /Plots/Create?Block=A.
        if (Request.Query.Count > 0) { await TryUpdateModelAsync(model, ""); ModelState.Clear(); model.Id = 0; }
        await LoadLookups(model);
        return View("Edit", model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public virtual async Task<IActionResult> Create(T model)
    {
        if (LayoutRequired && !SelectedLayoutId.HasValue) return LayoutRedirect();
        model.Id = 0;
        if (ModelState.IsValid && await Validate(model))
        {
            await BeforeSave(model);
            Set.Add(model);
            if (await TrySave())
            {
                TempData["Message"] = "Saved.";
                return HttpContext.FromEntry() ? RedirectToAction("Index", "PaymentEntry") : RedirectToAction(nameof(Index));
            }
            await SaveFailed(model);
        }
        await LoadLookups(model);
        return View("Edit", model);
    }

    [HttpGet]
    public virtual async Task<IActionResult> Edit(int id)
    {
        if (LayoutRequired && !SelectedLayoutId.HasValue) return LayoutRedirect();
        if (!await CanAccess(id, "Edit")) return Forbid();
        var model = await Set.FindAsync(id);
        if (model == null) return NotFound();
        await LoadLookups(model);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public virtual async Task<IActionResult> Edit(int id, T model)
    {
        if (LayoutRequired && !SelectedLayoutId.HasValue) return LayoutRedirect();
        if (!await CanAccess(id, "Edit")) return Forbid();
        model.Id = id;
        if (ModelState.IsValid && await Validate(model))
        {
            await BeforeSave(model);
            Set.Update(model);
            if (await TrySave())
            {
                TempData["Message"] = "Saved.";
                return HttpContext.FromEntry() ? RedirectToAction("Index", "PaymentEntry") : RedirectToAction(nameof(Index));
            }
            await SaveFailed(model);
        }
        await LoadLookups(model);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public virtual async Task<IActionResult> Delete(int id)
    {
        if (LayoutRequired && !SelectedLayoutId.HasValue) return LayoutRedirect();
        if (!await CanAccess(id, "Delete")) return Forbid();
        var model = await Set.FindAsync(id);
        if (model != null)
        {
            try
            {
                Set.Remove(model);
                await Db.SaveChangesAsync();
                TempData["Message"] = "Deleted.";
            }
            catch (DbUpdateException)
            {
                Db.ChangeTracker.Clear();
                TempData["Error"] = "This record is used by other records and cannot be deleted.";
            }
        }
        return RedirectToAction(nameof(Index));
    }

    private async Task<bool> TrySave()
    {
        try
        {
            await Db.SaveChangesAsync();
            return true;
        }
        catch (DbUpdateException)
        {
            Db.ChangeTracker.Clear();
            ModelState.AddModelError("", "Could not save: a duplicate or conflicting record exists.");
            return false;
        }
    }

    /// <summary>The automatic ID (CUST001, EXP001). It is given once and never changes, so what the form sends is not used.</summary>
    protected async Task<string> AutoCode(string prefix, int id, Expression<Func<T, string>> code)
    {
        var saved = id == 0 ? null : await Set.AsNoTracking().Where(x => x.Id == id).Select(code).FirstOrDefaultAsync();
        if (!string.IsNullOrWhiteSpace(saved)) return saved;
        var number = id != 0 ? id : (await Set.MaxAsync(x => (int?)x.Id) ?? 0) + 1;
        return $"{prefix}{number:000}";
    }
}
