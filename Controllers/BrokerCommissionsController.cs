using HSquare.Web.Data;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>Broker commission of the selected layout, per plot or per customer, and the payments made against it.</summary>
[Authorize(Roles = Roles.Finance)]
public class BrokerCommissionsController : LayoutController
{
    public BrokerCommissionsController(AppDbContext db) : base(db) { }

    private IQueryable<BrokerCommission> Commissions => Db.BrokerCommissions.Where(c => c.LayoutId == LayoutId);

    public async Task<IActionResult> Index() => View(await CommissionLedger.RowsAsync(Db, LayoutId));

    // ---------------------------------------------------------------- commission

    [HttpGet]
    public async Task<IActionResult> Create(int? plotSaleId, int? customerId)
    {
        var m = new BrokerCommission { PlotSaleId = plotSaleId, CustomerId = customerId ?? 0 };
        if (plotSaleId.HasValue)
            m.CustomerId = await Db.PlotSales.Where(s => s.Id == plotSaleId && s.LayoutId == LayoutId).Select(s => s.CustomerId).FirstOrDefaultAsync();
        return await Form(m);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> Create(BrokerCommission form)
    {
        form.Id = 0;
        return Save(form, new BrokerCommission { LayoutId = LayoutId, CustomerId = form.CustomerId });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var c = await Commissions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return c == null ? NotFound() : await Form(c);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, BrokerCommission form)
    {
        var c = await Commissions.FirstOrDefaultAsync(x => x.Id == id);
        if (c == null) return NotFound();
        form.Id = id;
        form.CustomerId = c.CustomerId;   // the customer is fixed once saved
        return await Save(form, c);
    }

    private async Task<IActionResult> Save(BrokerCommission form, BrokerCommission c)
    {
        var customer = await Db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == form.CustomerId);
        var sales = await SalesLedger.LinesAsync(Db, LayoutId, form.CustomerId);
        var others = await Commissions.AsNoTracking().Where(x => x.CustomerId == form.CustomerId && x.Id != form.Id).ToListAsync();
        var paid = form.Id == 0 ? 0 : await Db.BrokerCommissionPayments.Where(p => p.BrokerCommissionId == form.Id).SumAsync(p => (decimal?)p.Amount) ?? 0;
        var covered = form.IsPerCustomer ? sales.Where(s => s.Active).ToList() : sales.Where(s => s.SaleId == form.PlotSaleId && (s.Active || s.SaleId == c.PlotSaleId)).ToList();

        if (customer == null) ModelState.AddModelError("", "Select a customer.");
        else if (form.Id == 0 && customer.BrokerId == null) ModelState.AddModelError("", "This is a Direct Customer (no agent), so no commission applies.");
        else if (covered.Count == 0) ModelState.AddModelError("", form.IsPerCustomer ? "This customer has no plots in the current layout." : "Select a plot that is booked by this customer.");

        // One plot earns commission only once.
        if (others.Any(o => o.IsPerCustomer)) ModelState.AddModelError("", "This customer already has a commission that covers all plots. Edit that commission instead.");
        else if (form.IsPerCustomer && others.Any(o => sales.Any(s => s.Active && s.SaleId == o.PlotSaleId)))
            ModelState.AddModelError("", "This customer already has plot-based commission. Delete it first, or keep adding commission plot by plot.");
        else if (!form.IsPerCustomer && others.Any(o => o.PlotSaleId == form.PlotSaleId))
            ModelState.AddModelError("", "This plot already has a commission. Edit it, or record payments against it.");

        var percentage = form.CommissionType == BrokerCommission.Percentage;
        if (form.Rate <= 0) ModelState.AddModelError("", percentage ? "Enter the commission percentage." : "Enter the commission amount.");
        else if (percentage && form.Rate > 100) ModelState.AddModelError("", "The percentage cannot be more than 100.");
        else if (paid > 0 && CommissionLedger.AmountFor(form.CommissionType, form.Rate, covered) < paid)
            ModelState.AddModelError("", $"₹ {Fmt.Money(paid)} is already paid, so the commission cannot be less than that.");

        if (ModelState.IsValid)
        {
            if (paid == 0) c.BrokerId = customer.BrokerId ?? c.BrokerId;
            c.Basis = form.IsPerCustomer ? BrokerCommission.PerCustomer : BrokerCommission.PerPlot;
            c.PlotSaleId = form.IsPerCustomer ? null : covered[0].SaleId;
            c.PlotId = form.IsPerCustomer ? null : covered[0].PlotId;
            c.CommissionType = percentage ? BrokerCommission.Percentage : BrokerCommission.Fixed;
            c.Rate = form.Rate;
            c.Remarks = form.Remarks;
            if (c.Id == 0) Db.BrokerCommissions.Add(c);
            if (await Commit(c.CustomerId))
            {
                TempData["Message"] = "Commission saved.";
                return RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError("", "Could not save the commission. Please check the values.");
        }
        Db.ChangeTracker.Clear();
        return await Form(form);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var c = await Commissions.FirstOrDefaultAsync(x => x.Id == id);
        if (c == null) return NotFound();
        if (await Db.BrokerCommissionPayments.AnyAsync(p => p.BrokerCommissionId == id))
        {
            TempData["Error"] = "This commission has payments, so it cannot be deleted. Delete the payments first.";
            return RedirectToAction(nameof(History), new { id });
        }
        Db.BrokerCommissions.Remove(c);
        if (await Commit(c.CustomerId)) TempData["Message"] = "Commission deleted."; else TempData["Error"] = "The commission could not be deleted.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------------- payments

    /// <summary>Plots covered, amounts and payments of one commission.</summary>
    public async Task<IActionResult> History(int id)
    {
        var row = await Row(id);
        if (row == null) return NotFound();
        ViewBag.Payments = await Db.BrokerCommissionPayments.AsNoTracking().Where(p => p.BrokerCommissionId == id).OrderByDescending(p => p.Date).ThenByDescending(p => p.Id).ToListAsync();
        return View(row);
    }

    [HttpGet]
    public async Task<IActionResult> Pay(int id)
    {
        var row = await Row(id);
        if (row == null) return NotFound();
        if (row.Commission.PendingAmount <= 0)
        {
            TempData["Error"] = "Nothing is pending on this commission.";
            return RedirectToAction(nameof(History), new { id });
        }
        ViewBag.Row = row;
        ViewBag.Partners = await PartnerLedger.OptionsAsync(Db, LayoutId);
        return View(new BrokerCommissionPayment { Amount = row.Commission.PendingAmount });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Pay(int id, BrokerCommissionPayment p)
    {
        var row = await Row(id);
        if (row == null) return NotFound();
        if (ModelState.IsValid && (p.Amount <= 0 || p.Amount > row.Commission.PendingAmount))
            ModelState.AddModelError(nameof(p.Amount), $"Enter an amount between 0.01 and the pending amount, ₹ {Fmt.Money(row.Commission.PendingAmount)}.");
        if (!await PartnerLedger.IsPartnerAsync(Db, LayoutId, p.PartnerId)) ModelState.AddModelError(nameof(p.PartnerId), "Select a partner of this layout.");

        if (ModelState.IsValid)
        {
            p.Id = 0;   // "id" in the address is the commission, not the payment
            p.BrokerCommissionId = id;
            p.LayoutId = LayoutId;
            Db.BrokerCommissionPayments.Add(p);
            if (await Commit(row.Commission.CustomerId))
            {
                TempData["Message"] = $"Payment of ₹ {Fmt.Money(p.Amount)} to {row.Commission.Broker.Name} saved.";
                return HttpContext.FromEntry() ? RedirectToAction("Index", "PaymentEntry") : RedirectToAction(nameof(Index));
            }
            ModelState.AddModelError("", "Could not save the payment. Please check the values.");
        }
        ViewBag.Row = row;
        ViewBag.Partners = await PartnerLedger.OptionsAsync(Db, LayoutId);
        return View(p);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePayment(int id)
    {
        var p = await Db.BrokerCommissionPayments.Include(x => x.BrokerCommission).FirstOrDefaultAsync(x => x.Id == id && x.LayoutId == LayoutId);
        if (p == null) return NotFound();
        var commission = p.BrokerCommission;
        Db.BrokerCommissionPayments.Remove(p);
        if (await Commit(commission.CustomerId)) TempData["Message"] = "Payment deleted."; else TempData["Error"] = "The payment could not be deleted.";
        return RedirectToAction(nameof(History), new { id = commission.Id });
    }

    // ---------------------------------------------------------------- helpers

    private async Task<CommissionRow> Row(int id) => (await CommissionLedger.RowsAsync(Db, LayoutId, id: id)).FirstOrDefault();

    /// <summary>Saves and recalculates the customer's commission amounts as one unit.</summary>
    private async Task<bool> Commit(int customerId)
    {
        await using var tx = await Db.Database.BeginTransactionAsync();
        try
        {
            await Db.SaveChangesAsync();
            await CommissionLedger.RefreshAsync(Db, LayoutId, customerId);
            await tx.CommitAsync();
            return true;
        }
        catch (DbUpdateException) { return false; }
    }

    private async Task<IActionResult> Form(BrokerCommission m)
    {
        var lines = await SalesLedger.LinesAsync(Db, LayoutId);
        var others = await Commissions.AsNoTracking().Where(c => c.Id != m.Id).ToListAsync();
        ViewBag.Plots = lines.Where(l => l.Active || l.SaleId == m.PlotSaleId).OrderBy(l => PlanData.NaturalKey(l.PlotLabel))
            .Select(l => new CommissionPlot
            {
                SaleId = l.SaleId, CustomerId = l.CustomerId, Label = l.PlotLabel + (string.IsNullOrEmpty(l.PlotName) ? "" : " – " + l.PlotName), Actual = l.Actual, Active = l.Active,
                Taken = others.Any(o => o.PlotSaleId == l.SaleId || (o.IsPerCustomer && o.CustomerId == l.CustomerId))
            }).ToList();
        // Customers with a broker and at least one plot in this layout.
        var ids = lines.Where(l => l.Active).Select(l => l.CustomerId).Append(m.CustomerId).Distinct().ToList();
        ViewBag.Customers = await Db.Customers.AsNoTracking().Include(c => c.Broker).Where(c => ids.Contains(c.Id) && (c.BrokerId != null || c.Id == m.CustomerId)).OrderBy(c => c.Name).ToListAsync();
        return View("Edit", m);
    }
}

/// <summary>A plot offered on the commission form.</summary>
public class CommissionPlot
{
    public int SaleId { get; set; }
    public int CustomerId { get; set; }
    public string Label { get; set; }
    public decimal Actual { get; set; }
    public bool Active { get; set; }
    /// <summary>Another commission already covers this plot.</summary>
    public bool Taken { get; set; }
}
