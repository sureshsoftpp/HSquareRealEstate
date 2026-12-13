using HSquare.Web.Data;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>Plan / Grid View of the selected layout: every plot coloured by status, on the plan drawing and as a grid. Opened by "Open Layout" in Layout Master.</summary>
[Authorize(Roles = Roles.Finance)]
public class LayoutViewController : LayoutController
{
    public LayoutViewController(AppDbContext db) : base(db) { }

    /// <param name="show">A plot status group (Lists.PlotGroup); anything else shows all plots.</param>
    public async Task<IActionResult> Index(string show)
    {
        var layout = await Db.PropertyLayouts.AsNoTracking().FirstOrDefaultAsync(l => l.Id == LayoutId);
        if (layout == null) return RedirectToAction("Select", "Layouts");
        var vm = new LayoutViewVm
        {
            LayoutName = layout.Name, LayoutLocation = layout.Location, Plots = await PlanData.BuildAsync(Db, LayoutId),
            Filter = show is "Available" or "Advance / Booked" or "In Progress" or "Sold" ? show : "all"
        };
        if (layout.HasPlan)
        {
            vm.Plan = PlanData.Viewer(layout, vm.Plots, Url.Action("Image", "LayoutPlan", new { id = layout.Id, v = layout.PlanUpdatedOn?.Ticks }));
            vm.Plan.CanManage = true;
            vm.Plan.CanMap = User.IsInRole(Roles.Admin);
        }
        return View(vm);
    }
}
