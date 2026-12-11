using HSquare.Web.Data;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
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
        // Prefill from the link, e.g. /PlotSales/Create?PlotId=5 (from the layout plan).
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
                return RedirectToAction(nameof(Index));
            }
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
                return RedirectToAction(nameof(Index));
            }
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
            ModelState.AddModelError("", "Could not save: a duplicate or conflicting record exists (for example, the plot is already assigned to another customer).");
            return false;
        }
    }

    protected async Task<string> NextCode(string prefix)
    {
        var next = (await Set.MaxAsync(x => (int?)x.Id) ?? 0) + 1;
        return $"{prefix}{next:000}";
    }

    protected static string PlotText(Plot p) =>
        p.PlotCode + (string.IsNullOrEmpty(p.PlotNo) ? "" : " (" + p.PlotNo + ")");

    protected async Task PlotLookup()
    {
        var plots = await Db.Plots.AsNoTracking().Where(p => !SelectedLayoutId.HasValue || p.LayoutId == SelectedLayoutId.Value).OrderBy(p => p.PlotCode).ToListAsync();
        ViewBag.Plots = new SelectList(plots.Select(p => new { p.Id, Text = PlotText(p) }), "Id", "Text");
    }

    protected async Task CustomerLookup()
    {
        var c = await Db.Customers.AsNoTracking().Where(x => !SelectedLayoutId.HasValue || x.LayoutId == SelectedLayoutId.Value).OrderBy(x => x.Name).ToListAsync();
        ViewBag.Customers = new SelectList(c.Select(x => new { x.Id, Text = (x.CustomerCode ?? "") + " - " + x.Name }), "Id", "Text");
    }
}
