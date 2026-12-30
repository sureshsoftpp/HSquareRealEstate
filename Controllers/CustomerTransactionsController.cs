using HSquare.Web.Data;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>Receipts: header (date, customer, plot, actual / paid / pending) + one or more payment lines. Each line is stored as one receipt.</summary>
[Authorize(Roles = Roles.Finance)]
public class CustomerTransactionsController : LayoutController
{
    internal const string Refund = "Refund";
    public CustomerTransactionsController(AppDbContext db) : base(db) { }

    private IQueryable<CustomerTransaction> Receipts => Db.CustomerTransactions.Where(t => t.LayoutId == LayoutId);

    public async Task<IActionResult> Index()
    {
        ViewBag.AdminOnly = User.IsInRole(Roles.Admin) ? new HashSet<(int, int?)>()
            : (await Final.Where(s => s.LayoutId == LayoutId).Select(s => new { s.CustomerId, s.PlotId }).ToListAsync()).Select(s => (s.CustomerId, (int?)s.PlotId)).ToHashSet();
        return View(await Receipts.AsNoTracking().Include(t => t.Customer).Include(t => t.Plot).OrderByDescending(t => t.Date).ThenByDescending(t => t.Id).ToListAsync());
    }

    /// <summary>Bookings that are sold or registered (the rule of PlotSale.Locked). Only Admin may change or delete their receipts; new ones can be added by all.</summary>
    private IQueryable<PlotSale> Final => Db.PlotSales.AsNoTracking().Where(s => s.SoldOn != null || s.RegistrationDate != null);

    private async Task<bool> AdminOnly(CustomerTransaction t) => !User.IsInRole(Roles.Admin) && await Final.AnyAsync(s => s.PlotId == t.PlotId && s.CustomerId == t.CustomerId);

    private IActionResult RefuseAdminOnly()
    {
        TempData["Error"] = "This receipt belongs to a sold or registered plot. Only Admin can change or delete it.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>The receipt to print, save as PDF or send. The amounts are those right after this payment, so an old receipt prints the same again.</summary>
    [HttpGet]
    public async Task<IActionResult> Receipt(int id)
    {
        var t = await Receipts.AsNoTracking().Include(x => x.Customer).Include(x => x.Plot).FirstOrDefaultAsync(x => x.Id == id);
        if (t == null) return NotFound();
        var bookings = await Db.PlotSales.AsNoTracking().Where(s => s.PlotId == t.PlotId && s.CustomerId == t.CustomerId).ToListAsync();
        var paid = await Receipts.Where(x => x.PlotId == t.PlotId && x.CustomerId == t.CustomerId && (x.Date < t.Date || (x.Date == t.Date && x.Id <= t.Id))).SumAsync(x => x.Amount);
        return View(new ReceiptPrint
        {
            Receipt = t,
            LayoutName = await Db.PropertyLayouts.Where(l => l.Id == LayoutId).Select(l => l.Name).FirstAsync(),
            SaleAmount = t.CancelledSaleId != null ? null : bookings.Where(s => s.Status != SalesLedger.Cancelled && s.NegotiatedPrice > 0).Select(s => (decimal?)s.NegotiatedPrice).FirstOrDefault(),
            // A charge kept for an earlier, cancelled booking of the same plot is not a payment for this one.
            PaidSoFar = Math.Max(0, paid - bookings.Where(s => s.Status == SalesLedger.Cancelled).Sum(s => s.CancelCharge ?? 0)),
            Cancelled = bookings.FirstOrDefault(s => s.Id == t.CancelledSaleId)
        });
    }

    [HttpGet]
    public Task<IActionResult> Create(int? customerId, int? plotId) =>
        Form(new ReceiptForm { CustomerId = customerId ?? 0, PlotId = plotId ?? 0, Lines = { new ReceiptLine() } });

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Create(ReceiptForm form)
    {
        form.Id = 0;
        return Save(form, null);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var t = await Receipts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (t == null) return NotFound();
        if (await AdminOnly(t)) return RefuseAdminOnly();
        return await Form(new ReceiptForm
        {
            Id = id, Date = t.Date, CustomerId = t.CustomerId, PlotId = t.PlotId ?? 0,
            Lines = { new ReceiptLine { ReceiptCode = t.ReceiptCode, TransactionType = t.TransactionType, PaymentMode = t.PaymentMode, ReferenceUtr = t.ReferenceUtr,
                Amount = t.TransactionType == Refund ? Math.Abs(t.Amount) : t.Amount, ReceivedBy = t.ReceivedBy, PartnerId = t.PartnerId, Remarks = t.Remarks } }
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ReceiptForm form)
    {
        var t = await Receipts.FirstOrDefaultAsync(x => x.Id == id);
        if (t == null) return NotFound();
        if (await AdminOnly(t)) return RefuseAdminOnly();
        form.Id = id;
        return await Save(form, t);
    }

    private async Task<IActionResult> Save(ReceiptForm form, CustomerTransaction existing)
    {
        form.Lines ??= new();
        if (form.Lines.Count == 0) ModelState.AddModelError("", "Add at least one payment.");
        if (existing != null && form.Lines.Count > 1) ModelState.AddModelError("", "Edit one receipt at a time.");
        if (form.CustomerId == 0) ModelState.AddModelError("", "Select a customer.");
        else if (!await Db.PlotSales.AnyAsync(s => s.LayoutId == LayoutId && s.CustomerId == form.CustomerId && s.PlotId == form.PlotId))
            ModelState.AddModelError("", "Select a plot that is booked by this customer in the current layout.");
        if (form.Lines.Any(l => !(l.Amount > 0))) ModelState.AddModelError("", "Enter an amount greater than zero for every payment (for a refund choose the type Refund).");

        foreach (var partnerId in form.Lines.Select(l => l.PartnerId).Distinct())
            if (!await PartnerLedger.IsPartnerAsync(Db, LayoutId, partnerId)) ModelState.AddModelError("", "Select a partner of this layout.");

        // A refund for a plot the customer no longer holds belongs to the cancelled booking, and cannot be more than what is due for it.
        int? cancelledSaleId = null;
        if (ModelState.IsValid && form.Lines.Any(l => l.TransactionType == Refund))
        {
            var bookings = (await SalesLedger.LinesAsync(Db, LayoutId, form.CustomerId, existing?.Id)).Where(l => l.PlotId == form.PlotId).ToList();
            if (existing?.CancelledSaleId != null && bookings.Any(l => l.SaleId == existing.CancelledSaleId)) cancelledSaleId = existing.CancelledSaleId;
            else if (!bookings.Any(l => l.Active)) cancelledSaleId = bookings.Last().SaleId;
            if (cancelledSaleId != null && !bookings.Any(l => l.Active))
            {
                var booking = bookings.First(l => l.SaleId == cancelledSaleId);
                if (form.Lines.Sum(l => l.TransactionType == Refund ? l.Amount.Value : -l.Amount.Value) > booking.RefundDue)
                    ModelState.AddModelError("", $"This booking is cancelled and only ₹ {Fmt.Money(booking.RefundDue)} is to be refunded. To refund more, first reduce the cancellation charge under Cancellation & Refunds.");
            }
        }

        // Next payment date: saved together with the receipt.
        if (existing == null && ModelState.IsValid && (form.NextDate != null || form.NextAmount != null))
        {
            var due = (await DueLedger.PlotsAsync(Db, LayoutId, form.CustomerId)).FirstOrDefault(d => d.Line.PlotId == form.PlotId);
            var problem = due == null ? "This plot is no longer booked by the customer, so leave the next payment empty."
                : due.Plan.Count > 0 ? "This plot has a payment plan. Change the next date in the plan."
                : form.NextDate < form.Date ? "The next payment due date is before the transaction date."
                : DueLedger.SetNext(await Db.PlotSales.FirstAsync(s => s.Id == due.Line.SaleId), due.Line.Paid + form.Lines.Sum(l => l.TransactionType == Refund ? -l.Amount.Value : l.Amount.Value), form.NextDate, form.NextAmount);
            if (problem != null) ModelState.AddModelError("", problem);
        }

        if (ModelState.IsValid)
        {
            var plots = new List<int> { form.PlotId };
            if (existing?.PlotId != null) plots.Add(existing.PlotId.Value);

            var next = (await Db.CustomerTransactions.MaxAsync(x => (int?)x.Id) ?? 0) + 1;
            var saved = new List<CustomerTransaction>();
            foreach (var line in form.Lines)
            {
                var t = existing ?? new CustomerTransaction { LayoutId = LayoutId };
                t.Date = form.Date; t.CustomerId = form.CustomerId; t.PlotId = form.PlotId;
                if (string.IsNullOrWhiteSpace(t.ReceiptCode)) t.ReceiptCode = $"RCP{(existing != null ? existing.Id : next++):000}";   // automatic, never taken from the form
                t.TransactionType = line.TransactionType; t.PaymentMode = line.PaymentMode; t.ReferenceUtr = line.ReferenceUtr;
                t.Amount = line.TransactionType == Refund ? -line.Amount.Value : line.Amount.Value;   // refunds are stored negative
                t.ReceivedBy = !string.IsNullOrWhiteSpace(line.ReceivedBy) ? line.ReceivedBy : await PartnerLedger.NameAsync(Db, line.PartnerId);
                t.PartnerId = line.PartnerId; t.Remarks = line.Remarks;
                t.CancelledSaleId = line.TransactionType == Refund ? cancelledSaleId : null;
                if (existing == null) Db.CustomerTransactions.Add(t);
                saved.Add(t);
            }
            if (await Commit(plots))
            {
                TempData["SavedReceipts"] = string.Join(",", saved.Select(t => t.Id));   // the list offers to print them
                var now = (await DueLedger.PlotsAsync(Db, LayoutId, form.CustomerId)).FirstOrDefault(d => d.Line.PlotId == form.PlotId && d.Line.Pending > 0);
                TempData["Message"] = "Saved." + (now?.Next != null ? $" Next payment: ₹ {Fmt.Money(now.Next.Balance)} on {Fmt.Date(now.Next.DueDate)}."
                    : now?.NoDate > 0 ? $" Plot {now.Line.PlotLabel} has no next payment date yet. You can enter it in Payment Dues." : "");
                return HttpContext.FromEntry() ? RedirectToAction("Index", "PaymentEntry") : RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError("", "Could not save the payment. Please check the values.");
        }
        Db.ChangeTracker.Clear();
        return await Form(form);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var t = await Receipts.FirstOrDefaultAsync(x => x.Id == id);
        if (t == null) return NotFound();
        if (await AdminOnly(t)) return RefuseAdminOnly();
        Db.CustomerTransactions.Remove(t);
        if (await Commit(t.PlotId.HasValue ? new[] { t.PlotId.Value } : Array.Empty<int>())) TempData["Message"] = "Deleted.";
        else TempData["Error"] = "This receipt could not be deleted.";
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Saves and refreshes the plot statuses (Sold / In Progress) as one unit.</summary>
    private async Task<bool> Commit(IEnumerable<int> plotIds)
    {
        await using var tx = await Db.Database.BeginTransactionAsync();
        try
        {
            await Db.SaveChangesAsync();
            await SalesLedger.RefreshPlotsAsync(Db, plotIds);
            await tx.CommitAsync();
            return true;
        }
        catch (DbUpdateException) { return false; }
    }

    private async Task<IActionResult> Form(ReceiptForm form)
    {
        // Plots mapped to each customer in this layout. Cancelled allotments stay listed while money is held, so a refund can be recorded.
        var lines = await SalesLedger.LinesAsync(Db, LayoutId, excludeTransactionId: form.Id == 0 ? null : form.Id);
        ViewBag.Plots = lines.Where(l => l.Active || l.Paid != 0 || (l.CustomerId == form.CustomerId && l.PlotId == form.PlotId))
            .GroupBy(l => (l.CustomerId, l.PlotId)).Select(g => g.LastOrDefault(l => l.Active) ?? g.Last())
            .OrderBy(l => PlanData.NaturalKey(l.PlotLabel)).ToList();
        ViewBag.Dues = (await DueLedger.PlotsAsync(Db, LayoutId, excludeTransactionId: form.Id == 0 ? null : form.Id)).ToDictionary(d => d.Line.SaleId);
        ViewBag.Customers = new SelectList(await Db.Customers.AsNoTracking()
            .Where(c => c.Id == form.CustomerId || c.Sales.Any(s => s.LayoutId == LayoutId)).OrderBy(c => c.Name)
            .Select(c => new { c.Id, Text = c.Name + " - " + (c.Mobile ?? c.CustomerCode ?? "") }).ToListAsync(), "Id", "Text");
        ViewBag.History = await Receipts.AsNoTracking().Where(t => t.Id != form.Id).OrderByDescending(t => t.Date).ThenByDescending(t => t.Id).ToListAsync();
        ViewBag.Partners = await PartnerLedger.OptionsAsync(Db, LayoutId);
        return View("Edit", form);
    }
}
