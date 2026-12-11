using HSquare.Web.Data;
using Microsoft.AspNetCore.Authorization;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

[Authorize(Roles = Roles.Finance)]
public class PlotSalesController : CrudController<PlotSale>
{
    public PlotSalesController(AppDbContext db) : base(db) { }

    protected override IQueryable<PlotSale> Query() =>
        Set.AsNoTracking().Where(s => !SelectedLayoutId.HasValue || s.LayoutId == SelectedLayoutId.Value).Include(s => s.Plot).Include(s => s.Customer).OrderByDescending(s => s.SaleDate).ThenByDescending(s => s.Id);

    protected override async Task LoadLookups(PlotSale m)
    {
        await PlotLookup();
        await CustomerLookup();
    }

    protected override async Task<bool> Validate(PlotSale m)
    {
        if (SelectedLayoutId.HasValue && (!await Db.Plots.AnyAsync(p => p.Id == m.PlotId && p.LayoutId == SelectedLayoutId.Value) || !await Db.Customers.AnyAsync(c => c.Id == m.CustomerId && c.LayoutId == SelectedLayoutId.Value)))
        { ModelState.AddModelError("", "The selected plot or customer does not belong to the current layout."); return false; }

        // A plot already assigned to another customer cannot be sold to someone else.
        if (await Db.Customers.AnyAsync(c => c.PlotId == m.PlotId && c.Id != m.CustomerId && (!SelectedLayoutId.HasValue || c.LayoutId == SelectedLayoutId.Value)))
        {
            ModelState.AddModelError(nameof(m.PlotId), "This plot is already assigned to another customer.");
            return false;
        }

        if (m.Status != "Cancelled" &&
            await Set.AnyAsync(s => s.PlotId == m.PlotId && s.Status != "Cancelled" && s.Id != m.Id && (!SelectedLayoutId.HasValue || s.LayoutId == SelectedLayoutId.Value)))
        {
            ModelState.AddModelError(nameof(m.PlotId), "This plot already has an active sale/booking.");
            return false;
        }
        return true;
    }

    // Keep Plot Status in step with the sale: Booked / Sold, or back to Available when cancelled.
    protected override async Task BeforeSave(PlotSale m)
    {
        if (SelectedLayoutId.HasValue) m.LayoutId = SelectedLayoutId.Value;
        var plot = await Db.Plots.FirstOrDefaultAsync(p => p.Id == m.PlotId && (!SelectedLayoutId.HasValue || p.LayoutId == SelectedLayoutId.Value));
        if (plot != null) plot.Status = m.Status == "Cancelled" ? "Available" : (m.Status ?? "Booked");

        var customer = await Db.Customers.FirstOrDefaultAsync(c => c.Id == m.CustomerId && (!SelectedLayoutId.HasValue || c.LayoutId == SelectedLayoutId.Value));
        if (customer != null && customer.PlotId == null) customer.PlotId = m.PlotId;
    }
}
