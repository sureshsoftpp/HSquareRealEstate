using HSquare.Web.Data;
using Microsoft.AspNetCore.Authorization;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

[Authorize(Roles = Roles.FinanceAndBroker)]
public class CustomersController : CrudController<Customer>
{
    public CustomersController(AppDbContext db) : base(db) { }

    private bool IsBroker => User.IsInRole(Roles.Broker);

    // Brokers see only the customers they entered themselves, and no financial data.
    protected override IQueryable<Customer> Query()
    {
        var q = Set.AsNoTracking().Include(c => c.Plot).Include(c => c.Broker).AsQueryable();
        if (SelectedLayoutId.HasValue) q = q.Where(c => c.LayoutId == SelectedLayoutId.Value);
        if (IsBroker)
        {
            var brokerId = int.Parse(User.FindFirst("BrokerId")?.Value ?? "0");
            q = q.Where(c => c.BrokerId == brokerId);
        }
        else
        {
            q = q.Include(c => c.Sales).Include(c => c.Transactions);
        }
        return q.OrderBy(c => c.Name);
    }

    protected override async Task<bool> CanAccess(int id, string action)
    {
        if (IsBroker)
        {
            if (action == "Delete") return false;
            var brokerId = int.Parse(User.FindFirst("BrokerId")?.Value ?? "0");
            return await Set.AsNoTracking().AnyAsync(c => c.Id == id && c.BrokerId == brokerId);
        }
        return SelectedLayoutId.HasValue && await Set.AsNoTracking().AnyAsync(c => c.Id == id && c.LayoutId == SelectedLayoutId.Value);
    }

    // Only plots that are free (not assigned to another customer, not sold/cancelled/on hold) are offered.
    protected override async Task LoadLookups(Customer m)
    {
        var taken = Db.Customers.AsNoTracking().Where(c => !SelectedLayoutId.HasValue || c.LayoutId == SelectedLayoutId.Value)
            .Where(c => c.PlotId != null && c.Id != m.Id)
            .Select(c => (int)c.PlotId);
        var blocked = new[] { "Sold", "Cancelled", "On Hold" };

        var plots = await Db.Plots.AsNoTracking()
            .Where(p => (!SelectedLayoutId.HasValue || p.LayoutId == SelectedLayoutId.Value) && !taken.Contains(p.Id) && (!blocked.Contains(p.Status) || p.Id == m.PlotId))
            .OrderBy(p => p.PlotCode)
            .ToListAsync();

        ViewBag.Plots = new SelectList(plots.Select(p => new { p.Id, Text = PlotText(p) }), "Id", "Text");
        var brokers = await Db.Brokers.AsNoTracking().Where(b => b.IsActive && (!SelectedLayoutId.HasValue || b.LayoutId == SelectedLayoutId.Value)).OrderBy(b => b.Name).ToListAsync();
        ViewBag.Brokers = new SelectList(brokers, "Id", "Name");
    }

    protected override async Task<bool> Validate(Customer m)
    {
        if (SelectedLayoutId.HasValue && m.LayoutId != 0 && m.LayoutId != SelectedLayoutId.Value) return false;
        if (m.BrokerId.HasValue && !await Db.Brokers.AnyAsync(b => b.Id == m.BrokerId && b.LayoutId == SelectedLayoutId && b.IsActive))
        { ModelState.AddModelError(nameof(m.BrokerId), "Select a broker from this layout."); return false; }

        if (!m.PlotId.HasValue) return true;

        var holder = await Set.AsNoTracking()
            .Where(c => c.PlotId == m.PlotId && c.Id != m.Id && (!SelectedLayoutId.HasValue || c.LayoutId == SelectedLayoutId.Value))
            .Select(c => c.Name).FirstOrDefaultAsync();
        if (holder != null)
        {
            ModelState.AddModelError(nameof(m.PlotId), $"This plot is already assigned to customer '{holder}'. Please choose another plot.");
            return false;
        }

        var soldToOther = await Db.PlotSales.AsNoTracking()
            .AnyAsync(s => s.PlotId == m.PlotId && s.Status != "Cancelled" && s.CustomerId != m.Id && (!SelectedLayoutId.HasValue || s.LayoutId == SelectedLayoutId.Value));
        if (soldToOther)
        {
            ModelState.AddModelError(nameof(m.PlotId), "This plot already has an active booking/sale for another customer.");
            return false;
        }

        var plot = await Db.Plots.AsNoTracking().FirstOrDefaultAsync(p => p.Id == m.PlotId && (!SelectedLayoutId.HasValue || p.LayoutId == SelectedLayoutId.Value));
        if (plot == null)
        {
            ModelState.AddModelError(nameof(m.PlotId), "Selected plot was not found.");
            return false;
        }

        var currentPlot = m.Id == 0 ? null : await Set.AsNoTracking().Where(c => c.Id == m.Id).Select(c => c.PlotId).FirstOrDefaultAsync();
        if (currentPlot != m.PlotId && (plot.Status == "Sold" || plot.Status == "Cancelled" || plot.Status == "On Hold"))
        {
            ModelState.AddModelError(nameof(m.PlotId), $"This plot is '{plot.Status}' and cannot be assigned.");
            return false;
        }
        return true;
    }

    protected override async Task BeforeSave(Customer m)
    {
        if (SelectedLayoutId.HasValue) m.LayoutId = SelectedLayoutId.Value;
        if (IsBroker) m.BrokerId = int.Parse(User.FindFirst("BrokerId")?.Value ?? "0");
        else if (m.BrokerId.HasValue && !await Db.Brokers.AnyAsync(b => b.Id == m.BrokerId && b.LayoutId == m.LayoutId)) m.BrokerId = null;
        if (string.IsNullOrWhiteSpace(m.CustomerCode)) m.CustomerCode = await NextCode("CUST");

        int? oldPlot = null;
        if (m.Id == 0)
        {
            m.CreatedBy = User.Identity?.Name;
            m.CreatedOn = DateTime.Now;
        }
        else
        {
            var old = await Set.AsNoTracking().Where(c => c.Id == m.Id)
                .Select(c => new { c.CreatedBy, c.CreatedOn, c.PlotId }).FirstOrDefaultAsync();
            if (old != null)
            {
                m.CreatedBy = old.CreatedBy;   // audit fields are not editable
                m.CreatedOn = old.CreatedOn;
                oldPlot = old.PlotId;
            }
        }

        // Keep plot status in step: assigned plot -> Reserved; released plot -> Available.
        if (oldPlot != m.PlotId)
        {
            if (oldPlot.HasValue)
            {
                var op = await Db.Plots.FirstOrDefaultAsync(p => p.Id == oldPlot.Value && (!SelectedLayoutId.HasValue || p.LayoutId == SelectedLayoutId.Value));
                if (op != null && op.Status == "Reserved") op.Status = "Available";
            }
            if (m.PlotId.HasValue)
            {
                var np = await Db.Plots.FirstOrDefaultAsync(p => p.Id == m.PlotId.Value && (!SelectedLayoutId.HasValue || p.LayoutId == SelectedLayoutId.Value));
                if (np != null && np.Status == "Available") np.Status = "Reserved";
            }
        }
    }
}
