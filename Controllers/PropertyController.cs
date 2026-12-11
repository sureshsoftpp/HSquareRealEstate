using HSquare.Web.Data;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>Layout Master (Admin only). Parent of Plot Master and every other layout-owned record.</summary>
[Authorize(Roles = Roles.Admin)]
public class PropertyController : CrudController<PropertyLayout>
{
    public PropertyController(AppDbContext db) : base(db) { }

    protected override IQueryable<PropertyLayout> Query() => Set.AsNoTracking().Include(x => x.Plots).OrderBy(x => x.Name);

    // Plan image / zones are maintained on the Layout Plan screens, not on this form: keep them.
    protected override async Task BeforeSave(PropertyLayout m)
    {
        if (m.Id == 0) return;
        var old = await Set.AsNoTracking().FirstOrDefaultAsync(x => x.Id == m.Id);
        if (old == null) return;
        m.PlanImagePath = old.PlanImagePath; m.PlanOriginalPath = old.PlanOriginalPath; m.PlanWidth = old.PlanWidth;
        m.PlanHeight = old.PlanHeight; m.PlanZones = old.PlanZones; m.PlanUpdatedOn = old.PlanUpdatedOn;
    }

    [HttpPost, ValidateAntiForgeryToken]
    public override async Task<IActionResult> Delete(int id)
    {
        if (await Db.Plots.AnyAsync(p => p.LayoutId == id))
        {
            TempData["Error"] = "This layout has plots. Delete or move its plots first, or mark the layout inactive.";
            return RedirectToAction(nameof(Index));
        }
        return await base.Delete(id);
    }
}
