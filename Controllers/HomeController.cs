using HSquare.Web.Data;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

public class HomeController : Controller
{
    private readonly AppDbContext _db;
    public HomeController(AppDbContext db) { _db = db; }

    public async Task<IActionResult> Index()
    {
        if (User.IsInRole(Roles.Broker)) return RedirectToAction("Index", "BrokerPortal");
        if (!int.TryParse(HttpContext.Session.GetString("LayoutId"), out var layoutId)) return RedirectToAction("Select", "Layouts");
        var layout = await _db.PropertyLayouts.AsNoTracking().FirstOrDefaultAsync(l => l.Id == layoutId);
        if (layout == null) return RedirectToAction("Select", "Layouts");

        var plots = await PlanData.BuildAsync(_db, layoutId);
        var activeSales = _db.PlotSales.Where(s => s.LayoutId == layoutId && s.Status != "Cancelled");

        var vm = new DashboardVm
        {
            LayoutName = layout.Name,
            LayoutLocation = layout.Location,
            Plots = plots,
            TotalPlots = plots.Count,
            AvailablePlots = plots.Count(t => t.Group == "Available"),
            AdvanceBookedPlots = plots.Count(t => t.Group == "Advance / Booked"),
            InProgressPlots = plots.Count(t => t.Group == "In Progress"),
            SoldPlots = plots.Count(t => t.Group == "Sold"),
            OnHoldPlots = plots.Count(t => t.Group == "On Hold / Cancelled"),
            TotalPlotSaleValue = await activeSales.SumAsync(s => (decimal?)s.NegotiatedPrice) ?? 0,
            OutstandingFromCustomers = plots.Sum(p => p.Balance ?? 0),
            CustomerCollections = await _db.CustomerTransactions.Where(t => t.LayoutId == layoutId).SumAsync(t => (decimal?)t.Amount) ?? 0,
            OwnerPayments = await _db.OwnerPayments.Where(p => p.LayoutId == layoutId).SumAsync(p => (decimal?)p.Amount) ?? 0,
            TotalExpenses = await _db.Expenses.Where(x => x.LayoutId == layoutId).SumAsync(x => (decimal?)x.Amount) ?? 0,
            OwnerAgreementValue = layout.AgreementValue,
            FinanceReceived = await _db.FinanceTransactions.Where(t => t.LayoutId == layoutId).SumAsync(t => (decimal?)t.AmountReceived) ?? 0,
            FinanceReturned = await _db.FinanceTransactions.Where(t => t.LayoutId == layoutId).SumAsync(t => (decimal?)t.AmountReturned) ?? 0,
            CommissionTotal = await _db.BrokerCommissions.Where(c => c.LayoutId == layoutId).SumAsync(c => (decimal?)c.CommissionAmount) ?? 0,
            CommissionPaid = await _db.BrokerCommissions.Where(c => c.LayoutId == layoutId).SumAsync(c => (decimal?)c.PaidAmount) ?? 0,
        };
        if (layout.HasPlan)
        {
            vm.Plan = PlanData.Viewer(layout, plots, Url.Action("Image", "LayoutPlan", new { id = layout.Id, v = layout.PlanUpdatedOn?.Ticks }));
            vm.Plan.CanManage = true;
            vm.Plan.CanMap = User.IsInRole(Roles.Admin);
        }
        return View(vm);
    }

    [Microsoft.AspNetCore.Authorization.AllowAnonymous]
    public IActionResult Error() => Content("An unexpected error occurred.");
}
