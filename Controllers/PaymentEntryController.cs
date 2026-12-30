using HSquare.Web.Data;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>
/// Payment Entry: one start page for every payment (money in or money out). Each button opens the normal form of that payment
/// with ?from=entry, so Save comes back here. The Day Book shows all payments of a day.
/// </summary>
[Authorize(Roles = Roles.Finance)]
public class PaymentEntryController : LayoutController
{
    public PaymentEntryController(AppDbContext db) : base(db) { }

    /// <param name="pay">"agent" or "refund": shows who can be paid, to choose one.</param>
    [HttpGet]
    public async Task<IActionResult> Index(string pay)
    {
        var page = new PaymentEntryPage { Pay = pay is PaymentEntryPage.Agent or PaymentEntryPage.Refund ? pay : null };
        page.Commissions = (await CommissionLedger.RowsAsync(Db, LayoutId)).Where(r => r.Commission.PendingAmount > 0)
            .OrderBy(r => r.Commission.Broker?.Name).ThenBy(r => r.Commission.Customer?.Name).ToList();
        page.Refunds = (await CancellationsController.RowsAsync(Db, LayoutId, l => !l.Active && l.RefundDue > 0))
            .OrderBy(r => r.Line.RefundBy ?? DateTime.MaxValue).ThenBy(r => r.Customer.Name).ToList();
        page.Today = await Data.DayBook.EntriesAsync(Db, LayoutId, DateTime.Today, DateTime.Today, Url);
        // Receipts saved just now: offer to print them.
        var ids = (TempData["SavedReceipts"] as string ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToList();
        page.SavedReceipts = ids.Count == 0 ? new() : await Db.CustomerTransactions.AsNoTracking().Where(t => ids.Contains(t.Id) && t.LayoutId == LayoutId).OrderBy(t => t.Id).ToListAsync();
        return View(page);
    }

    /// <summary>All payments of one day, money in and money out.</summary>
    [HttpGet]
    public async Task<IActionResult> DayBook(DateTime? date)
    {
        var day = (date ?? DateTime.Today).Date;
        return View(new DayBookPage { Date = day, Entries = await Data.DayBook.EntriesAsync(Db, LayoutId, day, day, Url) });
    }
}
