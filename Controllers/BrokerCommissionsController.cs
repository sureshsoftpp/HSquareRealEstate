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
        if (form.BrokerId <= 0) form.BrokerId = c.BrokerId;   // not sent when the agent is fixed (already paid)
        form.ShareWithId = null;          // sharing is chosen when adding only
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

        // The agent of this commission: chosen on the form (the customer's agent by default). Fixed once something is paid.
        var agentId = paid == 0 && form.BrokerId > 0 ? form.BrokerId : form.Id == 0 ? customer?.BrokerId ?? 0 : c.BrokerId;
        if (agentId != c.BrokerId && !await Db.Brokers.AnyAsync(b => b.Id == agentId && b.IsActive)) ModelState.AddModelError(nameof(form.BrokerId), "Select an active agent.");
        var shareWith = form.Id == 0 && form.ShareWithId > 0 && form.ShareWithId != agentId ? form.ShareWithId : null;
        if (shareWith != null && !await Db.Brokers.AnyAsync(b => b.Id == shareWith && b.IsActive)) ModelState.AddModelError(nameof(form.ShareWithId), "Select an active agent to share with.");

        // One plot earns commission only once per agent. Two agents can each have their own share.
        foreach (var a in new[] { agentId, shareWith ?? 0 }.Where(a => a > 0).Distinct())
        {
            var mine = others.Where(o => o.BrokerId == a).ToList();
            var who = a == agentId ? "This agent" : "The second agent";
            if (mine.Any(o => o.IsPerCustomer)) ModelState.AddModelError("", $"{who} already has a commission that covers all plots of this customer. Edit that commission instead.");
            else if (form.IsPerCustomer && mine.Any(o => sales.Any(s => s.Active && s.SaleId == o.PlotSaleId)))
                ModelState.AddModelError("", $"{who} already has plot-based commission for this customer. Delete it first, or keep adding commission plot by plot.");
            else if (!form.IsPerCustomer && mine.Any(o => o.PlotSaleId == form.PlotSaleId))
                ModelState.AddModelError("", $"{who} already has a commission on this plot. Edit it, or record payments against it.");
        }

        var type = form.CommissionType is BrokerCommission.Percentage or BrokerCommission.PerCent ? form.CommissionType : BrokerCommission.Fixed;
        if (form.Rate <= 0) ModelState.AddModelError("", type switch { BrokerCommission.Percentage => "Enter the commission percentage.", BrokerCommission.PerCent => "Enter the commission amount per cent.", _ => "Enter the commission amount." });
        else if (type == BrokerCommission.Percentage && form.Rate > 100) ModelState.AddModelError("", "The percentage cannot be more than 100.");
        else if (type == BrokerCommission.PerCent && covered.Any(s => s.Active) && covered.Where(s => s.Active).Sum(s => s.Cent ?? 0) <= 0)
            ModelState.AddModelError("", "The plot has no area in cent, so ₹ per cent cannot be used. Enter the cent in Plot Master, or choose another commission type.");
        else if (paid > 0 && CommissionLedger.AmountFor(type, form.Rate, covered) < paid)
            ModelState.AddModelError("", $"₹ {Fmt.Money(paid)} is already paid, so the commission cannot be less than that.");

        if (ModelState.IsValid)
        {
            // Shared equally: each agent gets half the rate; the second one takes the rounding difference.
            var myRate = shareWith == null ? form.Rate : Math.Round(form.Rate / 2, 2, MidpointRounding.AwayFromZero);
            void Fill(BrokerCommission x, int broker, decimal rate, string note)
            {
                x.BrokerId = broker;
                x.Basis = form.IsPerCustomer ? BrokerCommission.PerCustomer : BrokerCommission.PerPlot;
                x.PlotSaleId = form.IsPerCustomer ? null : covered[0].SaleId;
                x.PlotId = form.IsPerCustomer ? null : covered[0].PlotId;
                x.CommissionType = type;
                x.Rate = rate;
                x.Remarks = string.Join(" · ", new[] { note, form.Remarks }.Where(t => !string.IsNullOrWhiteSpace(t)));
                if (x.Remarks.Length > 500) x.Remarks = x.Remarks[..500];
            }
            string Shared(int other) => $"Shared 50/50 with {Db.Brokers.Where(b => b.Id == other).Select(b => b.Name).FirstOrDefault()}";
            Fill(c, agentId, myRate, shareWith == null ? null : Shared(shareWith.Value));
            if (c.Id == 0) Db.BrokerCommissions.Add(c);
            if (shareWith != null)
            {
                var second = new BrokerCommission { LayoutId = LayoutId, CustomerId = c.CustomerId };
                Fill(second, shareWith.Value, form.Rate - myRate, Shared(agentId));
                Db.BrokerCommissions.Add(second);
            }
            if (await Commit(c.CustomerId))
            {
                TempData["Message"] = shareWith == null ? "Commission saved." : "Commission saved and shared equally between the two agents.";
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
        var others = await Commissions.AsNoTracking().Include(c => c.Broker).Where(c => c.Id != m.Id).ToListAsync();
        // Customers with a broker and at least one plot in this layout.
        var ids = lines.Where(l => l.Active).Select(l => l.CustomerId).Append(m.CustomerId).Distinct().ToList();
        var customers = await Db.Customers.AsNoTracking().Include(c => c.Broker).Where(c => ids.Contains(c.Id) && (c.BrokerId != null || c.Id == m.CustomerId)).OrderBy(c => c.Name).ToListAsync();
        ViewBag.Plots = lines.Where(l => l.Active || l.SaleId == m.PlotSaleId).OrderBy(l => PlanData.NaturalKey(l.PlotLabel))
            .Select(l => new CommissionPlot
            {
                SaleId = l.SaleId, CustomerId = l.CustomerId, Label = l.PlotLabel + (string.IsNullOrEmpty(l.PlotName) ? "" : " – " + l.PlotName), Actual = l.Actual, Active = l.Active, Cent = l.Cent ?? 0,
                Agents = others.Where(o => o.PlotSaleId == l.SaleId || (o.IsPerCustomer && o.CustomerId == l.CustomerId)).Select(o => new CommissionAgent { Id = o.BrokerId, Name = o.Broker?.Name }).DistinctBy(a => a.Id).ToList()
            }).ToList();
        ViewBag.Customers = customers;
        ViewBag.Agents = await Db.Brokers.AsNoTracking().Where(b => b.IsActive || b.Id == m.BrokerId).OrderBy(b => b.Name).Select(b => new Broker { Id = b.Id, Name = b.Name }).ToListAsync();
        ViewBag.Paid = m.Id != 0 && await Db.BrokerCommissionPayments.AnyAsync(p => p.BrokerCommissionId == m.Id);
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
    public decimal Cent { get; set; }
    public bool Active { get; set; }
    /// <summary>Agents who already have a commission on this plot. The same agent cannot get a second one; another agent can (a shared plot).</summary>
    public List<CommissionAgent> Agents { get; set; } = new();
}

public class CommissionAgent
{
    public int Id { get; set; }
    public string Name { get; set; }
}
