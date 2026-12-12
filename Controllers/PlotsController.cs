using HSquare.Web.Data;
using Microsoft.AspNetCore.Authorization;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

[Authorize(Roles = Roles.Finance)]
public class PlotsController : CrudController<Plot>
{
    public PlotsController(AppDbContext db) : base(db) { }

    protected override IQueryable<Plot> Query() => Set.AsNoTracking().Where(p => !SelectedLayoutId.HasValue || p.LayoutId == SelectedLayoutId.Value).OrderBy(p => p.PlotCode);

    private Task<PlotSale> ActiveSale(int plotId) => Db.PlotSales.AsNoTracking().Include(s => s.Customer)
        .Where(s => s.PlotId == plotId && s.Status != SalesLedger.Cancelled).OrderByDescending(s => s.Id).FirstOrDefaultAsync();

    protected override async Task LoadLookups(Plot m)
    {
        ViewBag.Sale = m.Id == 0 ? null : await ActiveSale(m.Id);
        ViewBag.Statuses = new SelectList(Lists.ManualPlotStatuses.Append(m.Status).Where(s => !string.IsNullOrEmpty(s)).Distinct());
    }

    protected override async Task<bool> Validate(Plot m)
    {
        if (await Set.AnyAsync(x => x.PlotCode == m.PlotCode && x.LayoutId == SelectedLayoutId && x.Id != m.Id))
        {
            ModelState.AddModelError(nameof(m.PlotCode), "This Plot ID already exists.");
            return false;
        }
        return true;
    }

    protected override async Task BeforeSave(Plot m)
    {
        if (SelectedLayoutId.HasValue) m.LayoutId = SelectedLayoutId.Value;
        if (m.Id != 0)
        {
            var old = await Set.AsNoTracking().Where(p => p.Id == m.Id).Select(p => new { p.PlanShape, p.Status }).FirstOrDefaultAsync();
            // The plan outline is maintained in the Plan Mapper, not on this form: keep it.
            m.PlanShape = old?.PlanShape;
            // The status of an allotted plot follows its mapping and receipts, not this form.
            if (await ActiveSale(m.Id) != null) m.Status = old?.Status;
        }
        if (string.IsNullOrWhiteSpace(m.Status)) m.Status = SalesLedger.Available;
    }
}
