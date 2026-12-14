using HSquare.Web.Data;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>Partners ▸ Shares &amp; balance of the selected layout: shares, who paid or collected what, and each partner's balance.</summary>
[Authorize(Roles = Roles.Finance)]
public class PartnershipController : LayoutController
{
    private const string EntryPrefix = "entry:";
    public PartnershipController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index() => View(await PartnerLedger.SummaryAsync(Db, LayoutId));

    /// <summary>All entries of one partner, with the share and the balance.</summary>
    public async Task<IActionResult> Statement(int id)
    {
        var s = await PartnerLedger.SummaryAsync(Db, LayoutId);
        var p = s.Partners.FirstOrDefault(x => x.Partner.Id == id);
        if (p == null) return NotFound();
        ViewBag.Summary = s;
        return View(p);
    }

    // ---------------------------------------------------------------- shares

    [Authorize(Roles = Roles.Admin), HttpGet]
    public async Task<IActionResult> Shares()
    {
        var rows = await Db.LayoutPartners.AsNoTracking().Where(x => x.LayoutId == LayoutId).OrderByDescending(x => x.SharePercent).ThenBy(x => x.Partner.Name)
            .Select(x => new ShareRow { PartnerId = x.PartnerId, SharePercent = x.SharePercent }).ToListAsync();
        return await SharesPage(new SharesForm { Rows = rows });
    }

    [Authorize(Roles = Roles.Admin), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Shares(SharesForm form)
    {
        form.Rows = (form.Rows ?? new()).Where(r => r.PartnerId != 0 || r.SharePercent != null).ToList();
        var old = await Db.LayoutPartners.Include(x => x.Partner).Where(x => x.LayoutId == LayoutId).ToListAsync();
        var known = await Db.Partners.Where(p => p.IsActive).Select(p => p.Id).ToListAsync();
        known.AddRange(old.Select(x => x.PartnerId));

        if (form.Rows.Any(r => !known.Contains(r.PartnerId))) ModelState.AddModelError("", "Select a partner in every row.");
        else if (form.Rows.GroupBy(r => r.PartnerId).Any(g => g.Count() > 1)) ModelState.AddModelError("", "Each partner can be entered only once.");
        if (form.Rows.Any(r => !(r.SharePercent > 0) || decimal.Round(r.SharePercent.Value, 2) != r.SharePercent)) ModelState.AddModelError("", "Enter a share above 0 for every partner, with at most 2 decimals.");
        else if (form.Rows.Count > 0 && form.Rows.Sum(r => r.SharePercent) != 100) ModelState.AddModelError("", $"The shares must total 100%. They now total {Fmt.Num(form.Rows.Sum(r => r.SharePercent))}%.");

        var removed = old.Where(x => form.Rows.All(r => r.PartnerId != x.PartnerId)).ToList();
        if (removed.Count > 0)
        {
            var used = (await PartnerLedger.SummaryAsync(Db, LayoutId)).Entries.Where(e => e.PartnerId != null).Select(e => e.PartnerId.Value).ToHashSet();
            used.UnionWith(await Db.FinancePeople.Where(p => p.LayoutId == LayoutId && p.PartnerId != null).Select(p => p.PartnerId.Value).ToListAsync());
            foreach (var x in removed.Where(x => used.Contains(x.PartnerId)))
                ModelState.AddModelError("", $"{x.Partner.Name} has payments in this layout, so this partner cannot be removed.");
        }
        if (!ModelState.IsValid) return await SharesPage(form);

        Db.LayoutPartners.RemoveRange(removed);
        foreach (var r in form.Rows)
        {
            var x = old.FirstOrDefault(o => o.PartnerId == r.PartnerId);
            if (x == null) Db.LayoutPartners.Add(x = new LayoutPartner { LayoutId = LayoutId, PartnerId = r.PartnerId });
            x.SharePercent = r.SharePercent.Value;
        }
        await Db.SaveChangesAsync();
        TempData["Message"] = "Partner shares saved.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> SharesPage(SharesForm form)
    {
        var used = form.Rows.Select(r => r.PartnerId).ToList();
        ViewBag.Partners = await Db.Partners.AsNoTracking().Where(p => p.IsActive || used.Contains(p.Id)).OrderBy(p => p.Name).ToListAsync();
        return View(form);
    }

    // ---------------------------------------------------------------- who paid / who collected

    [HttpGet]
    public async Task<IActionResult> Entries()
    {
        var s = await PartnerLedger.SummaryAsync(Db, LayoutId);
        if (s.Partners.Count == 0) return RedirectToAction(nameof(Index));
        return View(s);
    }

    /// <summary>Posts one field per changed entry: "entry:{kind}:{id}" = partner id, or empty for the joint fund.</summary>
    [HttpPost, ValidateAntiForgeryToken, ActionName("Entries")]
    public async Task<IActionResult> SaveEntries()
    {
        var s = await PartnerLedger.SummaryAsync(Db, LayoutId);
        var changed = 0;
        foreach (var field in Request.Form.Where(f => f.Key.StartsWith(EntryPrefix, StringComparison.Ordinal)))
        {
            var parts = field.Key.Split(':');
            int? partnerId = int.TryParse(field.Value, out var n) ? n : null;
            var entry = parts.Length == 3 && int.TryParse(parts[2], out var id) ? s.Entries.FirstOrDefault(e => e.Kind == parts[1] && e.Id == id && e.Kind != PartnerEntry.Funding) : null;
            if (entry == null || (partnerId != null && s.Partners.All(p => p.Partner.Id != partnerId))) return BadRequest();
            if (entry.PartnerId == partnerId) continue;
            if (entry.Kind == PartnerEntry.Receipt) (await Db.CustomerTransactions.FindAsync(entry.Id)).PartnerId = partnerId;
            else if (entry.Kind == PartnerEntry.Expense) (await Db.Expenses.FindAsync(entry.Id)).PartnerId = partnerId;
            else if (entry.Kind == PartnerEntry.Land) (await Db.OwnerPayments.FindAsync(entry.Id)).PartnerId = partnerId;
            else (await Db.BrokerCommissionPayments.FindAsync(entry.Id)).PartnerId = partnerId;
            changed++;
        }
        await Db.SaveChangesAsync();
        TempData["Message"] = changed == 0 ? "Nothing was changed." : $"{changed} entr{(changed == 1 ? "y" : "ies")} updated.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------------- money in / out

    [HttpGet]
    public async Task<IActionResult> Money(int? partnerId, bool paidOut = false) => await MoneyPage(new PartnerMoneyForm { PartnerId = partnerId ?? 0, PaidOut = paidOut });

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Money(PartnerMoneyForm form)
    {
        if (form.PartnerId != 0 && !await PartnerLedger.IsPartnerAsync(Db, LayoutId, form.PartnerId)) ModelState.AddModelError(nameof(form.PartnerId), "Select a partner of this layout.");
        if (!ModelState.IsValid) return await MoneyPage(form);

        // Every partner has one funding person in the layout, created with the first payment.
        var name = await PartnerLedger.NameAsync(Db, form.PartnerId);
        var person = await Db.FinancePeople.FirstOrDefaultAsync(p => p.LayoutId == LayoutId && p.PartnerId == form.PartnerId);
        if (person == null)
        {
            if (await Db.FinancePeople.AnyAsync(p => p.LayoutId == LayoutId && p.PersonName == name))
            {
                // Never link by name alone: the money already recorded there may be a loan.
                ModelState.AddModelError("", $"Project Funding already has a person named {name}. If this is the same person and the money is partner money (not a loan), open Project Funding, click Edit next to the name, select the partner there and save. Then record this payment.");
                return await MoneyPage(form);
            }
            person = new FinancePerson { LayoutId = LayoutId, PersonName = name, PartnerId = form.PartnerId };
            Db.FinancePeople.Add(person);
        }
        Db.FinanceTransactions.Add(new FinanceTransaction
        {
            LayoutId = LayoutId, FinancePerson = person, Date = form.Date, FundingSource = "Partner", TransactionType = form.PaidOut ? "Returned" : "Received",
            AmountReceived = form.PaidOut ? 0 : form.Amount.Value, AmountReturned = form.PaidOut ? form.Amount.Value : 0, PaymentMode = form.PaymentMode, Remarks = form.Remarks
        });
        await Db.SaveChangesAsync();
        TempData["Message"] = form.PaidOut ? $"Payment of ₹ {Fmt.Money(form.Amount)} to {name} saved." : $"₹ {Fmt.Money(form.Amount)} paid in by {name} saved.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> MoneyPage(PartnerMoneyForm form)
    {
        var s = await PartnerLedger.SummaryAsync(Db, LayoutId);
        if (s.Partners.Count == 0) return RedirectToAction(nameof(Index));
        ViewBag.Summary = s;
        return View("Money", form);
    }
}
