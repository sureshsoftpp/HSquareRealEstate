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

    /// <summary>Preview on the form: what the pasted link, coordinates or address points to.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MapPreview(string text)
    {
        var (place, error) = await GoogleMap.ResolveAsync(text?.Length > 4000 ? text[..4000] : text);
        return Json(new { place, error, embed = place == null ? null : GoogleMap.EmbedUrl(place), open = place == null ? null : GoogleMap.OpenUrl(place) });
    }

    protected override async Task<bool> Validate(PropertyLayout m)
    {
        if (string.IsNullOrEmpty(m.ProjectStage)) m.ProjectStage = Lists.Ongoing;
        if (!Lists.ProjectStages.Contains(m.ProjectStage)) ModelState.AddModelError(nameof(m.ProjectStage), "Select Ongoing, Upcoming or Completed.");
        var (place, error) = await GoogleMap.ResolveAsync(m.MapInput);
        if (error != null) ModelState.AddModelError(nameof(m.MapInput), error);
        m.MapLocation = place;
        return ModelState.IsValid;
    }

    // Plan image / zones are maintained on the Layout Plan screens, not on this form: keep them.
    protected override async Task BeforeSave(PropertyLayout m)
    {
        if (m.Id == 0) return;
        var old = await Set.AsNoTracking().FirstOrDefaultAsync(x => x.Id == m.Id);
        if (old == null) return;
        m.PlanImagePath = old.PlanImagePath; m.PlanOriginalPath = old.PlanOriginalPath; m.PlanWidth = old.PlanWidth;
        m.PlanHeight = old.PlanHeight; m.PlanZones = old.PlanZones; m.PlanUpdatedOn = old.PlanUpdatedOn;
        m.OtherCosts = old.OtherCosts; m.AgreementValue = old.AgreementValue;   // no longer on the form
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
