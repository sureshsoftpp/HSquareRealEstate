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
        if (Request.Method == "GET" && string.IsNullOrWhiteSpace(m.PlotNo)) m.PlotNo = m.PlotCode;   // older plot with only a Plot ID
        ViewBag.Sale = m.Id == 0 ? null : await ActiveSale(m.Id);
        ViewBag.Statuses = new SelectList(Lists.ManualPlotStatuses.Append(m.Status).Where(s => !string.IsNullOrEmpty(s)).Distinct());
    }

    protected override async Task<bool> Validate(Plot m)
    {
        m.PlotNo = m.PlotNo?.Trim();
        if (string.IsNullOrEmpty(m.PlotNo))
        {
            ModelState.AddModelError(nameof(m.PlotNo), "Enter the plot number.");
            return false;
        }
        // The same plot entered twice could be booked by two customers. The number may repeat only in another block.
        var number = m.PlotNo;
        var block = m.Block?.Trim() ?? "";
        if (await Set.AnyAsync(x => x.LayoutId == SelectedLayoutId && x.Id != m.Id && (x.Block ?? "").Trim() == block
            && (x.PlotNo == null || x.PlotNo.Trim() == "" ? x.PlotCode : x.PlotNo).Trim() == number))
        {
            ModelState.AddModelError(nameof(m.PlotNo), $"Plot number {number} already exists{(block == "" ? "" : " in block " + block)}. If it is a different plot, enter its Block / Phase under More details.");
            return false;
        }
        // Sold or registered: the size and rate stay as they were sold. Empty values may be filled in.
        if (m.Id != 0 && await ActiveSale(m.Id) is { Locked: true })
        {
            var old = await Set.AsNoTracking().Where(p => p.Id == m.Id).Select(p => new { p.Cent, p.AreaSqFt, p.RatePerCent }).FirstAsync();
            if ((old.Cent > 0 && m.Cent != old.Cent) || (old.AreaSqFt > 0 && m.AreaSqFt != old.AreaSqFt) || (old.RatePerCent > 0 && m.RatePerCent != old.RatePerCent))
            {
                ModelState.AddModelError("", "This plot is sold or registered, so its cent, area and rate cannot be changed.");
                return false;
            }
        }
        return true;
    }

    protected override async Task BeforeSave(Plot m)
    {
        if (SelectedLayoutId.HasValue) m.LayoutId = SelectedLayoutId.Value;
        if (m.Id != 0)
        {
            var old = await Set.AsNoTracking().Where(p => p.Id == m.Id).Select(p => new { p.PlanShape, p.Status, p.PlotCode, p.PlotNo }).FirstOrDefaultAsync();
            if (string.IsNullOrWhiteSpace(old?.PlotNo) || old.PlotNo.Trim() == m.PlotNo) m.PlotCode = old?.PlotCode;
            // The plan outline is maintained in the Plan Mapper, not on this form: keep it.
            m.PlanShape = old?.PlanShape;
            // The status of an allotted plot follows its mapping and receipts, not this form.
            if (await ActiveSale(m.Id) != null) m.Status = old?.Status;
        }
        if (string.IsNullOrWhiteSpace(m.Status)) m.Status = SalesLedger.Available;
        m.PlotCode ??= await NewCode(m);
    }

    /// <summary>The Plot ID is not on the form: it is the plot number, with the block (or a count) added when another plot has that ID.</summary>
    private async Task<string> NewCode(Plot m)
    {
        var used = (await Set.Where(p => p.LayoutId == m.LayoutId && p.Id != m.Id).Select(p => p.PlotCode).ToListAsync()).ToHashSet(StringComparer.OrdinalIgnoreCase);
        // The column holds 100 characters.
        string Join(string extra) => m.PlotNo[..Math.Min(m.PlotNo.Length, 100 - extra.Length)] + extra;
        var block = m.Block?.Trim() ?? "";
        var code = used.Contains(m.PlotNo) && block != "" ? Join("-" + block[..Math.Min(block.Length, 40)]) : m.PlotNo;
        for (var n = 2; used.Contains(code); n++) code = Join("-" + n);
        return code;
    }
}
