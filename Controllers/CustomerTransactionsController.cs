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
    private const string Refund = "Refund";
    public CustomerTransactionsController(AppDbContext db) : base(db) { }

    private IQueryable<CustomerTransaction> Receipts => Db.CustomerTransactions.Where(t => t.LayoutId == LayoutId);

    public async Task<IActionResult> Index() =>
        View(await Receipts.AsNoTracking().Include(t => t.Customer).Include(t => t.Plot).OrderByDescending(t => t.Date).ThenByDescending(t => t.Id).ToListAsync());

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
        return await Form(new ReceiptForm
        {
            Id = id, Date = t.Date, CustomerId = t.CustomerId, PlotId = t.PlotId ?? 0,
            Lines = { new ReceiptLine { ReceiptCode = t.ReceiptCode, TransactionType = t.TransactionType, PaymentMode = t.PaymentMode, ReferenceUtr = t.ReferenceUtr,
                Amount = t.TransactionType == Refund ? Math.Abs(t.Amount) : t.Amount, ReceivedBy = t.ReceivedBy, Remarks = t.Remarks } }
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, ReceiptForm form)
    {
        var t = await Receipts.FirstOrDefaultAsync(x => x.Id == id);
        if (t == null) return NotFound();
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
            ModelState.AddModelError("", "Select a plot that is mapped to this customer in the current layout.");
        if (form.Lines.Any(l => !(l.Amount > 0))) ModelState.AddModelError("", "Enter an amount greater than zero for every payment (for a refund choose the type Refund).");

        if (ModelState.IsValid)
        {
            var plots = new List<int> { form.PlotId };
            if (existing?.PlotId != null) plots.Add(existing.PlotId.Value);

            var next = (await Db.CustomerTransactions.MaxAsync(x => (int?)x.Id) ?? 0) + 1;
            foreach (var line in form.Lines)
            {
                var t = existing ?? new CustomerTransaction { LayoutId = LayoutId };
                t.Date = form.Date; t.CustomerId = form.CustomerId; t.PlotId = form.PlotId;
                t.ReceiptCode = !string.IsNullOrWhiteSpace(line.ReceiptCode) ? line.ReceiptCode.Trim() : existing?.ReceiptCode ?? $"RCP{next++:000}";
                t.TransactionType = line.TransactionType; t.PaymentMode = line.PaymentMode; t.ReferenceUtr = line.ReferenceUtr;
                t.Amount = line.TransactionType == Refund ? -line.Amount.Value : line.Amount.Value;   // refunds are stored negative
                t.ReceivedBy = line.ReceivedBy; t.Remarks = line.Remarks;
                if (existing == null) Db.CustomerTransactions.Add(t);
            }
            if (await Commit(plots))
            {
                TempData["Message"] = "Saved.";
                return RedirectToAction(nameof(Index));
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
        ViewBag.Customers = new SelectList(await Db.Customers.AsNoTracking()
            .Where(c => c.Id == form.CustomerId || c.Sales.Any(s => s.LayoutId == LayoutId)).OrderBy(c => c.Name)
            .Select(c => new { c.Id, Text = c.Name + " - " + (c.Mobile ?? c.CustomerCode ?? "") }).ToListAsync(), "Id", "Text");
        ViewBag.History = await Receipts.AsNoTracking().Where(t => t.Id != form.Id).OrderByDescending(t => t.Date).ThenByDescending(t => t.Id).ToListAsync();
        return View("Edit", form);
    }
}
