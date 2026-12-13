using HSquare.Web.Data;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>Refunds: what must still be returned for cancelled bookings, and what was returned. A refund is a customer transaction with a negative amount.</summary>
[Authorize(Roles = Roles.Finance)]
public class RefundsController : LayoutController
{
    public RefundsController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index()
    {
        var cancelled = await CancellationsController.RowsAsync(Db, LayoutId, l => !l.Active);
        return View(new RefundList
        {
            Due = cancelled.Where(r => r.Line.RefundDue > 0).OrderBy(r => r.Line.RefundBy ?? DateTime.MaxValue).ThenBy(r => r.Line.CancelledOn).ToList(),
            Charges = cancelled.Sum(r => Math.Clamp(r.Line.CancelCharge, 0, Math.Max(0, r.Line.Paid))),
            Paid = await Db.CustomerTransactions.AsNoTracking().Include(t => t.Customer).Include(t => t.Plot).Where(t => t.LayoutId == LayoutId && t.Amount < 0)
                .OrderByDescending(t => t.Date).ThenByDescending(t => t.Id).ToListAsync()
        });
    }

    /// <param name="id">PlotSale id of the cancelled booking.</param>
    [HttpGet]
    public async Task<IActionResult> Pay(int id)
    {
        var row = await Row(id);
        if (row == null) return NotFound();
        if (row.Line.RefundDue <= 0)
        {
            TempData["Error"] = "There is nothing to refund for this booking.";
            return RedirectToAction("Details", "Cancellations", new { id });
        }
        return await PayForm(row, new RefundForm { Amount = row.Line.RefundDue });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Pay(int id, RefundForm form)
    {
        var row = await Row(id);
        if (row == null) return NotFound();
        var line = row.Line;
        if (form.Date == null) ModelState.AddModelError("", "Enter the refund date.");
        else if (form.Date > DateTime.Today) ModelState.AddModelError("", "The refund date cannot be in the future.");
        else if (form.Date < (line.CancelledOn ?? line.SaleDate)) ModelState.AddModelError("", "The refund date is before the cancellation date.");
        if (!(form.Amount > 0) || decimal.Round(form.Amount.Value, 2) != form.Amount) ModelState.AddModelError("", "Enter an amount greater than zero (up to 2 decimals).");
        else if (form.Amount > line.RefundDue) ModelState.AddModelError("", $"The amount is more than what is still to be refunded (₹ {Fmt.Money(line.RefundDue)}).");
        if (string.IsNullOrWhiteSpace(form.PaymentMode)) ModelState.AddModelError("", "Select how the money was paid.");
        if (!await PartnerLedger.IsPartnerAsync(Db, LayoutId, form.PartnerId)) ModelState.AddModelError("", "Select a partner of this layout.");

        if (ModelState.IsValid)
        {
            var next = (await Db.CustomerTransactions.MaxAsync(t => (int?)t.Id) ?? 0) + 1;
            Db.CustomerTransactions.Add(new CustomerTransaction
            {
                LayoutId = LayoutId, CustomerId = line.CustomerId, PlotId = line.PlotId, CancelledSaleId = id, ReceiptCode = $"RFD{next:000}",
                Date = form.Date.Value.Date, TransactionType = CustomerTransactionsController.Refund, Amount = -form.Amount.Value, PaymentMode = form.PaymentMode, ReferenceUtr = form.Reference?.Trim(),
                PartnerId = form.PartnerId, ReceivedBy = !string.IsNullOrWhiteSpace(form.PaidBy) ? form.PaidBy.Trim() : await PartnerLedger.NameAsync(Db, form.PartnerId), Remarks = form.Remarks?.Trim()
            });
            if (await SalesLedger.CommitAsync(Db, LayoutId, new[] { line.PlotId }, line.CustomerId))
            {
                var rest = line.RefundDue - form.Amount.Value;
                TempData["Message"] = $"Refund of ₹ {Fmt.Money(form.Amount)} saved. " + (rest > 0 ? $"Still to refund: ₹ {Fmt.Money(rest)}." : "Everything is refunded.") + " Print the voucher below and get the customer's signature.";
                return RedirectToAction("Details", "Cancellations", new { id });
            }
            ModelState.AddModelError("", "Could not save the refund. Please check the values.");
        }
        return await PayForm(row, form);
    }

    private async Task<BookingRow> Row(int saleId) => (await CancellationsController.RowsAsync(Db, LayoutId, l => l.SaleId == saleId && !l.Active)).FirstOrDefault();

    private async Task<IActionResult> PayForm(BookingRow row, RefundForm form)
    {
        ViewBag.Partners = await PartnerLedger.OptionsAsync(Db, LayoutId);
        return View("Pay", new RefundPage { Line = row.Line, Customer = row.Customer, Form = form });
    }
}
