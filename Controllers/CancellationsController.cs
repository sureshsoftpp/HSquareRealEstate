using HSquare.Web.Data;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>Cancellation &amp; Refunds: releases a plot with date, reason and cancellation charge, and lists the refunds. Receipts are kept; the rest of the money is returned with RefundsController.Pay.</summary>
[Authorize(Roles = Roles.Finance)]
public class CancellationsController : LayoutController
{
    public CancellationsController(AppDbContext db) : base(db) { }

    /// <param name="show">The open tab: a constant of CancellationList.</param>
    public async Task<IActionResult> Index(string show)
    {
        var cancelled = await RowsAsync(Db, LayoutId, l => !l.Active);
        return View(new CancellationList
        {
            Show = show is CancellationList.ToRefund or CancellationList.Refunded ? show : CancellationList.All,
            Cancelled = cancelled.OrderByDescending(r => r.Line.CancelledOn).ThenByDescending(r => r.Line.SaleId).ToList(),
            Due = cancelled.Where(r => r.Line.RefundDue > 0).OrderBy(r => r.Line.RefundBy ?? DateTime.MaxValue).ThenBy(r => r.Line.CancelledOn).ToList(),
            Charges = cancelled.Sum(r => Math.Clamp(r.Line.CancelCharge, 0, Math.Max(0, r.Line.Paid))),
            Paid = await Db.CustomerTransactions.AsNoTracking().Include(t => t.Customer).Include(t => t.Plot).Where(t => t.LayoutId == LayoutId && t.Amount < 0)
                .OrderByDescending(t => t.Date).ThenByDescending(t => t.Id).ToListAsync()
        });
    }

    /// <param name="id">PlotSale id. Empty = choose the booking first.</param>
    [HttpGet]
    public async Task<IActionResult> Create(int? id)
    {
        if (id == null) return View("Choose", (await RowsAsync(Db, LayoutId, l => l.Active)).OrderBy(r => r.Customer.Name).ThenBy(r => PlanData.NaturalKey(r.Line.PlotLabel)).ToList());
        var page = await Page(id.Value, active: true);
        if (page == null) return NotFound();
        if (page.Line.Registered) { TempData["Error"] = CustomerPlotMappingsController.RegisteredMessage(page.Line.PlotLabel); return RedirectToAction(nameof(Create), new { id = (int?)null }); }
        page.Form = new CancelForm { Date = DateTime.Today };
        return View(page);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int id, CancelForm form)
    {
        var page = await Page(id, active: true);
        if (page == null) return NotFound();
        if (page.Line.Registered) ModelState.AddModelError("", CustomerPlotMappingsController.RegisteredMessage(page.Line.PlotLabel));
        Check(form, page.Line);
        if (ModelState.IsValid)
        {
            var sale = await Db.PlotSales.FirstAsync(s => s.Id == id);
            sale.Status = SalesLedger.Cancelled;
            sale.ActivePlotId = null;
            sale.CancelledBy = User.Identity?.Name;
            Apply(sale, form, page.Line);
            if (await SalesLedger.CommitAsync(Db, LayoutId, new[] { sale.PlotId }, sale.CustomerId))
            {
                var refund = Math.Max(0, page.Line.Paid - sale.CancelCharge.Value);
                TempData["Message"] = $"Booking of plot {page.Line.PlotLabel} cancelled. The plot is free again." + (refund > 0 ? $" Refund to pay: ₹ {Fmt.Money(refund)}." : "");
                return RedirectToAction(nameof(Details), new { id });
            }
            ModelState.AddModelError("", "Could not cancel the booking. Please check the values.");
        }
        page.Form = form;
        return View(page);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var page = await Page(id, active: false);
        if (page == null) return NotFound();
        page.Form = new CancelForm { Date = page.Line.CancelledOn, Reason = page.Line.CancelReason, Charge = page.Line.CancelCharge, RefundBy = page.Line.RefundBy };
        return View(page);
    }

    /// <summary>Corrects the date, reason, charge or refund date.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Details(int id, CancelForm form)
    {
        var page = await Page(id, active: false);
        if (page == null) return NotFound();
        Check(form, page.Line);
        if (ModelState.IsValid)
        {
            var sale = await Db.PlotSales.FirstAsync(s => s.Id == id);
            Apply(sale, form, page.Line);
            if (await SalesLedger.CommitAsync(Db, LayoutId, new[] { sale.PlotId }, sale.CustomerId))
            {
                TempData["Message"] = "Saved.";
                return RedirectToAction(nameof(Details), new { id });
            }
            ModelState.AddModelError("", "Could not save. Please check the values.");
        }
        page.Form = form;
        return View(page);
    }

    /// <summary>Undoes a cancellation made by mistake: the customer gets the plot back at the same price.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int id)
    {
        var page = await Page(id, active: false);
        if (page == null) return NotFound();
        var sale = await Db.PlotSales.Include(s => s.Plot).FirstAsync(s => s.Id == id);
        string error = null;
        if (page.Refunds.Count > 0) error = "A refund was already paid for this booking. Delete the refund first if it was a mistake, or make a new booking.";
        else if (await Db.PlotSales.AnyAsync(s => s.PlotId == sale.PlotId && s.Status != SalesLedger.Cancelled)) error = $"Plot {page.Line.PlotLabel} is booked again, so this booking cannot be brought back.";
        else if (Lists.BlockedPlotStatuses.Contains(sale.Plot.Status)) error = $"Plot {page.Line.PlotLabel} is '{sale.Plot.Status}' in Plot Master. Change that first.";
        else
        {
            sale.Status = SalesLedger.InProgress;   // CommitAsync works out In Progress or Sold
            sale.ActivePlotId = sale.PlotId;
            sale.CancelledOn = sale.RefundBy = null;
            sale.CancelReason = sale.CancelledBy = null;
            sale.CancelCharge = null;
            if (!await SalesLedger.CommitAsync(Db, LayoutId, new[] { sale.PlotId }, sale.CustomerId)) error = "The booking could not be brought back. The plot may have been booked just now.";
        }
        if (error != null) { TempData["Error"] = error; return RedirectToAction(nameof(Details), new { id }); }
        TempData["Message"] = $"The booking of plot {page.Line.PlotLabel} is active again.";
        return RedirectToAction("Edit", "CustomerPlotMappings", new { id = sale.MappingId });
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>Bookings of a layout with their customers.</summary>
    internal static async Task<List<BookingRow>> RowsAsync(AppDbContext db, int layoutId, Func<SaleLine, bool> which)
    {
        var lines = (await SalesLedger.LinesAsync(db, layoutId)).Where(which).ToList();
        var ids = lines.Select(l => l.CustomerId).Distinct().ToList();
        var customers = await db.Customers.AsNoTracking().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id);
        return lines.Select(l => new BookingRow { Line = l, Customer = customers[l.CustomerId] }).ToList();
    }

    private async Task<CancelPage> Page(int saleId, bool active)
    {
        var rows = await RowsAsync(Db, LayoutId, _ => true);
        var row = rows.FirstOrDefault(r => r.Line.SaleId == saleId && r.Line.Active == active);
        if (row == null) return null;
        var page = new CancelPage { Line = row.Line, Customer = row.Customer };
        if (active)
        {
            var commission = await Db.BrokerCommissions.AsNoTracking().Include(c => c.Broker)
                .FirstOrDefaultAsync(c => c.LayoutId == LayoutId && c.CustomerId == row.Line.CustomerId && (c.PlotSaleId == saleId || c.PlotSaleId == null));
            if (commission != null)
                page.AgentNote = $"This plot will no longer earn commission for agent {commission.Broker.Name}. Paid to the agent so far: ₹ {Fmt.Money(commission.PaidAmount)}. If that is more than the new commission, Agent Commission shows it as overpaid.";
            return page;
        }
        page.BookedAgain = rows.Any(r => r.Line.Active && r.Line.PlotId == row.Line.PlotId && r.Line.CustomerId == row.Line.CustomerId);
        page.Refunds = await Db.CustomerTransactions.AsNoTracking().Where(t => t.CancelledSaleId == saleId).OrderBy(t => t.Date).ThenBy(t => t.Id).ToListAsync();
        return page;
    }

    private void Check(CancelForm form, SaleLine line)
    {
        var held = Math.Max(0, line.Paid);
        if (form.Date == null) ModelState.AddModelError("", "Enter the cancellation date.");
        else if (form.Date > DateTime.Today) ModelState.AddModelError("", "The cancellation date cannot be in the future.");
        else if (form.Date < line.SaleDate) ModelState.AddModelError("", $"The cancellation date is before the booking date ({Fmt.Date(line.SaleDate)}).");
        if (string.IsNullOrWhiteSpace(form.Reason)) ModelState.AddModelError("", "Enter the reason.");
        var charge = form.Charge ?? 0;
        if (charge < 0 || decimal.Round(charge, 2) != charge) ModelState.AddModelError("", "The cancellation charge must be zero or more (up to 2 decimals).");
        else if (charge > held) ModelState.AddModelError("", $"The cancellation charge is more than the customer's money that you still hold (₹ {Fmt.Money(held)}).");
        else if (charge < held && (form.RefundBy < form.Date || form.RefundBy?.Year > 2100)) ModelState.AddModelError("", "Please check the refund date: it must not be before the cancellation date.");
    }

    private static void Apply(PlotSale sale, CancelForm form, SaleLine line)
    {
        sale.CancelledOn = form.Date.Value.Date;
        sale.CancelReason = form.Reason.Trim();
        sale.CancelCharge = form.Charge ?? 0;
        sale.RefundBy = line.Paid > sale.CancelCharge ? form.RefundBy?.Date : null;   // nothing to refund: no date
    }
}
