using HSquare.Web.Data;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>After login, Admin/Accountant pick a layout; every layout-owned screen is then filtered by its Layout ID.</summary>
[Authorize(Roles = Roles.Finance)]
public class LayoutsController : Controller
{
    private readonly AppDbContext db;
    public LayoutsController(AppDbContext d) { db = d; }

    [HttpGet]
    public async Task<IActionResult> Select()
    {
        var layouts = await db.PropertyLayouts.AsNoTracking().Where(x => x.IsActive).OrderBy(x => x.Name).ToListAsync();
        ViewBag.Stats = await PlotStats();
        return View(layouts);
    }

    /// <summary>Open Layout: remember the selected Layout ID and go to its dashboard or, from Layout Master, to its plan and plots.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Select(int layoutId, bool plan = false)
    {
        var layout = await db.PropertyLayouts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == layoutId && x.IsActive);
        if (layout == null) return NotFound();
        HttpContext.Session.SetString("LayoutId", layout.Id.ToString());
        HttpContext.Session.SetString("LayoutName", layout.Name);
        return RedirectToAction("Index", plan ? "LayoutView" : "Home");
    }

    // LayoutId -> plot counts by dashboard group.
    private async Task<Dictionary<int, Dictionary<string, int>>> PlotStats()
    {
        var rows = await db.Plots.AsNoTracking().GroupBy(p => new { p.LayoutId, p.Status })
            .Select(g => new { g.Key.LayoutId, g.Key.Status, Count = g.Count() }).ToListAsync();
        return rows.GroupBy(r => r.LayoutId).ToDictionary(g => g.Key,
            g => g.GroupBy(r => Lists.PlotGroup(r.Status)).ToDictionary(x => x.Key, x => x.Sum(r => r.Count)));
    }
}
