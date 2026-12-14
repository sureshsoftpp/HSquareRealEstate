using HSquare.Web.Data;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>The broker's own customers, payments and commissions, across all layouts.</summary>
[Authorize(Roles = Roles.Broker)]
public class BrokerPortalController : Controller
{
    private readonly AppDbContext db;
    public BrokerPortalController(AppDbContext d) { db = d; }

    private int BrokerId => int.Parse(User.FindFirst("BrokerId")!.Value);

    public async Task<IActionResult> Index()
    {
        var id = BrokerId;
        ViewBag.CustomerCount = await db.Customers.CountAsync(c => c.BrokerId == id);
        ViewBag.Collections = await db.CustomerTransactions.Where(t => t.Customer.BrokerId == id).SumAsync(t => (decimal?)t.Amount) ?? 0;
        ViewBag.Commission = await db.BrokerCommissions.Where(c => c.BrokerId == id).SumAsync(c => (decimal?)c.CommissionAmount) ?? 0;
        ViewBag.Paid = await db.BrokerCommissions.Where(c => c.BrokerId == id).SumAsync(c => (decimal?)c.PaidAmount) ?? 0;
        return View();
    }

    public async Task<IActionResult> Customers()
    {
        var id = BrokerId;
        return View(await db.Customers.AsNoTracking().Where(c => c.BrokerId == id)
            .Include(c => c.Sales.Where(s => s.Status != SalesLedger.Cancelled)).ThenInclude(s => s.Plot).ThenInclude(p => p.Layout).OrderBy(c => c.Name).ToListAsync());
    }

    public async Task<IActionResult> Payments(int? customerId)
    {
        var id = BrokerId;
        var q = db.CustomerTransactions.AsNoTracking().Where(t => t.Customer.BrokerId == id);
        if (customerId.HasValue) q = q.Where(t => t.CustomerId == customerId);
        return View(await q.Include(t => t.Customer).Include(t => t.Plot).ThenInclude(p => p.Layout).OrderByDescending(t => t.Date).ToListAsync());
    }

    /// <summary>The broker's commissions and, below them, every payment received.</summary>
    public async Task<IActionResult> Commission()
    {
        var id = BrokerId;
        ViewBag.Payments = await db.BrokerCommissionPayments.AsNoTracking().Where(p => p.BrokerCommission.BrokerId == id)
            .Include(p => p.BrokerCommission).ThenInclude(c => c.Plot).Include(p => p.BrokerCommission).ThenInclude(c => c.Customer)
            .OrderByDescending(p => p.Date).ThenByDescending(p => p.Id).ToListAsync();
        return View(await CommissionLedger.RowsAsync(db, brokerId: id));
    }

    /// <summary>The old address of the payments, now on the commission page.</summary>
    public IActionResult CommissionHistory() => RedirectToAction(nameof(Commission));

    /// <summary>Coloured plan of any active layout. Customer details only for the broker's own customers.</summary>
    public async Task<IActionResult> Plan(int? id)
    {
        var layouts = (await db.PropertyLayouts.AsNoTracking().Where(l => l.IsActive).OrderBy(l => l.Name).ToListAsync()).Where(l => l.HasPlan).ToList();
        var layout = layouts.FirstOrDefault(l => l.Id == id) ?? layouts.FirstOrDefault();
        ViewBag.Layouts = new SelectList(layouts, "Id", "Name", layout?.Id);
        if (layout == null) return View((PlanViewerVm)null);

        var plots = await PlanData.BuildAsync(db, layout.Id, BrokerId);
        var vm = PlanData.Viewer(layout, plots, Url.Action("Image", "LayoutPlan", new { id = layout.Id, v = layout.PlanUpdatedOn?.Ticks }));
        vm.IsBroker = true;
        return View(vm);
    }
}
