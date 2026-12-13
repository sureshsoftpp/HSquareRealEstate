using HSquare.Web.Data;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>Payment Dues: overdue customers and coming payments of the selected layout, and the payment plan of each plot.</summary>
[Authorize(Roles = Roles.Finance)]
public class PaymentDuesController : LayoutController
{
    private const int MaxLines = 120;
    public PaymentDuesController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index(string show) => View(new DuesPage
    {
        Show = show is DuesPage.Coming or DuesPage.All ? show : DuesPage.Overdue,
        Plots = (await DueLedger.PlotsAsync(Db, LayoutId)).OrderBy(p => p.Customer.Name).ThenBy(p => PlanData.NaturalKey(p.Line.PlotLabel)).ToList()
    });

    /// <param name="id">PlotSale id (an active allotment of the selected layout).</param>
    [HttpGet]
    public async Task<IActionResult> Plan(int id)
    {
        var plot = await Find(id);
        if (plot == null) return NotFound();
        ViewBag.Lines = plot.Plan.Select(p => new PlanLine { DueDate = p.DueDate, Amount = p.Amount, Remarks = p.Remarks }).ToList();
        return View(plot);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Plan(int id, PlanForm form)
    {
        var plot = await Find(id);
        if (plot == null) return NotFound();
        if (plot.Line.PlanLocked) return Refuse(plot);
        form.Lines ??= new();
        if (ModelState.IsValid && Problem(plot, form.Lines) is { } problem) ModelState.AddModelError("", problem);
        if (!ModelState.IsValid)
        {
            ViewBag.Lines = form.Lines;
            return View(plot);
        }

        Db.PlotInstallments.RemoveRange(await Db.PlotInstallments.Where(i => i.PlotSaleId == id).ToListAsync());
        Db.PlotInstallments.AddRange(form.Lines.OrderBy(l => l.DueDate).Select(l => new PlotInstallment { PlotSaleId = id, DueDate = l.DueDate.Value.Date, Amount = l.Amount.Value, Remarks = l.Remarks?.Trim() }));
        var sale = await Db.PlotSales.FirstAsync(s => s.Id == id);
        sale.NextDueDate = null;   // from now on the plan gives the next date
        sale.NextDueTotal = null;
        await Db.SaveChangesAsync();
        TempData["Message"] = $"Payment plan of plot {plot.Line.PlotLabel} saved.";
        return RedirectToAction(nameof(Plan), new { id });
    }

    /// <summary>Sets (or with an empty date removes) the next payment date of a plot without a payment plan.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> NextDate(int id, DateTime? date, decimal? amount)
    {
        var plot = await Find(id);
        if (plot == null) return NotFound();
        if (plot.Line.PlanLocked) return Refuse(plot);
        var problem = !ModelState.IsValid ? "Please check the date and the amount."
            : plot.Plan.Count > 0 ? "This plot has a payment plan. Change the dates in the plan."
            : DueLedger.SetNext(await Db.PlotSales.FirstAsync(s => s.Id == id), plot.Line.Paid, date, amount);
        if (problem != null) TempData["Error"] = problem;
        else
        {
            await Db.SaveChangesAsync();
            TempData["Message"] = $"Next payment date of plot {plot.Line.PlotLabel} {(date == null ? "removed" : "saved")}.";
        }
        return RedirectToAction(nameof(Plan), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePlan(int id)
    {
        var plot = await Find(id);
        if (plot == null) return NotFound();
        if (plot.Line.PlanLocked) return Refuse(plot);
        Db.PlotInstallments.RemoveRange(await Db.PlotInstallments.Where(i => i.PlotSaleId == id).ToListAsync());
        await Db.SaveChangesAsync();
        TempData["Message"] = $"Payment plan of plot {plot.Line.PlotLabel} deleted. Receipts are not changed.";
        return RedirectToAction(nameof(Plan), new { id });
    }

    /// <summary>Sold and fully paid: the plan stays as it was agreed.</summary>
    private IActionResult Refuse(PlotDues plot)
    {
        TempData["Error"] = $"Plot {plot.Line.PlotLabel} is sold and fully paid, so its payment dates cannot be changed.";
        return RedirectToAction(nameof(Plan), new { id = plot.Line.SaleId });
    }

    private async Task<PlotDues> Find(int saleId) => (await DueLedger.PlotsAsync(Db, LayoutId, saleId: saleId)).FirstOrDefault();

    /// <summary>Why this plan cannot be saved, or null when it can.</summary>
    private static string Problem(PlotDues plot, List<PlanLine> lines)
    {
        if (plot.Line.Actual <= 0) return "Enter the sale amount of this plot in Customer and Plot Mapping first.";
        if (lines.Count == 0) return "Add at least one payment, or use Make plan.";
        if (lines.Count > MaxLines) return $"A plan can have up to {MaxLines} payments.";
        if (lines.Any(l => l.DueDate == null)) return "Enter the due date of every payment.";
        if (lines.Any(l => !(l.Amount > 0) || decimal.Round(l.Amount.Value, 2) != l.Amount)) return "Enter an amount greater than zero for every payment (up to 2 decimals).";
        if (lines.Any(l => l.DueDate < plot.Start)) return $"A due date is before the agreement start date ({Fmt.Date(plot.Start)}).";
        if (lines.Any(l => l.DueDate > plot.End)) return $"A due date is after the agreement end date ({Fmt.Date(plot.End)}).";
        if (lines.Any(l => l.DueDate.Value.Year is < 2000 or > 2100)) return "Please check the year of the due dates.";
        var difference = plot.Line.Actual - lines.Sum(l => l.Amount.Value);
        if (difference < 0) return $"The plan is ₹ {Fmt.Money(-difference)} more than the sale amount.";
        if (difference > 0 && plot.End == null) return $"The plan is ₹ {Fmt.Money(difference)} less than the sale amount. Add a payment for it, or enter the agreement end date in the mapping.";
        return null;
    }
}
