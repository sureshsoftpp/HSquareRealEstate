using HSquare.Web.Data;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>
/// Project Funding of the selected layout, on one page: the fund providers (borrowed, returned, still to return), own money and every entry.
/// The links add / edit / person open a form on the same page.
/// </summary>
[Authorize(Roles = Roles.Finance)]
public class ProjectFundingController : LayoutController
{
    public ProjectFundingController(AppDbContext db) : base(db) { }

    private Task<List<FinancePerson>> People() =>
        Db.FinancePeople.Include(p => p.Transactions).Include(p => p.Partner).Where(p => p.LayoutId == LayoutId).OrderBy(p => p.PersonName).ToListAsync();

    /// <param name="show">Show the entries of this person only.</param>
    /// <param name="add">"borrow" or "return": opens the entry form (for <paramref name="personId"/>).</param>
    /// <param name="edit">Opens this entry.</param>
    /// <param name="person">Opens this person.</param>
    [HttpGet]
    public async Task<IActionResult> Index(int? show, string add, int? personId, int? edit, int? person)
    {
        var page = new FundingPage();
        if (edit != null)
        {
            var t = await Db.FinanceTransactions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == edit && x.LayoutId == LayoutId);
            if (t == null) return NotFound();
            if (IsDouble(t)) return Back("This entry has an amount received and an amount returned. Delete it and enter the two amounts separately.", true);
            page.Entry = new FundingEntryForm
            {
                Id = t.Id, Returned = t.AmountReturned > 0, IsExtra = t.IsExtra, PersonId = t.FinancePersonId, Date = t.Date, Amount = t.AmountReturned > 0 ? t.AmountReturned : t.AmountReceived,
                FundingSource = t.FundingSource, PaymentMode = t.PaymentMode, Remarks = t.Remarks
            };
        }
        else if (person != null)
        {
            var p = await Db.FinancePeople.AsNoTracking().FirstOrDefaultAsync(x => x.Id == person && x.LayoutId == LayoutId);
            if (p == null) return NotFound();
            page.Person = new FundingPersonForm { Id = p.Id, Name = p.PersonName, Terms = new FundingTerms(p), Kind = p.PartnerId?.ToString() ?? (p.IsOwn ? FundingPersonForm.Own : FundingPersonForm.Borrowed), Remarks = p.Remarks };
        }
        else if (add is "borrow" or "return")
            page.Entry = new FundingEntryForm { Returned = add == "return", PersonId = personId };
        return await Page(page, show);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveEntry(FundingEntryForm entry)
    {
        var people = await People();
        FinanceTransaction t = null;
        if (entry.Id != 0)
        {
            t = people.SelectMany(p => p.Transactions).FirstOrDefault(x => x.Id == entry.Id);
            if (t == null || IsDouble(t)) return NotFound();
        }
        var before = t?.FinancePerson;
        var person = people.FirstOrDefault(p => p.Id == entry.PersonId);
        if (entry.PersonId == FundingEntryForm.NewPerson)
        {
            var name = (entry.NewName ?? "").Trim();
            if (entry.Returned) ModelState.AddModelError("", "Money can be returned only to a person who gave money before.");
            else if (name.Length == 0) ModelState.AddModelError("", "Enter the name of the new person.");
            else if (SameName(people, name, 0)) ModelState.AddModelError("", $"{name} is already in the list. Select the name there.");
            else
            {
                person = new FinancePerson { LayoutId = LayoutId, PersonName = name, IsOwn = entry.NewIsOwn, Transactions = new List<FinanceTransaction>() };
                if (person.IsLender) entry.Terms.CopyTo(person);
            }
        }
        else if (entry.PersonId != null && person == null) ModelState.AddModelError("", "Select a fund provider of this layout.");

        var note = "";
        if (ModelState.IsValid)
        {
            var check = await Check.StartAsync(Db, LayoutId, entry.Date, person, before);
            if (person.Id == 0) Db.FinancePeople.Add(person);
            if (t == null) person.Transactions.Add(t = new FinanceTransaction { LayoutId = LayoutId, FinancePerson = person });
            else t.FinancePerson = person;
            t.Date = entry.Date;
            t.AmountReceived = entry.Returned ? 0 : entry.Amount.Value;
            t.AmountReturned = entry.Returned ? entry.Amount.Value : 0;
            t.IsExtra = entry.Returned && entry.IsExtra && person.IsLender;
            t.TransactionType = entry.Returned ? "Returned" : "Received";
            t.FundingSource = entry.FundingSource;
            t.PaymentMode = entry.PaymentMode;
            t.Remarks = entry.Remarks;
            Db.ChangeTracker.DetectChanges();   // moves the entry between the persons' lists

            if (check.Problem() is { } problem)
            {
                // Interest or a profit share may be paid in advance; then only tell it.
                if (t.IsExtra && ExtraTypes.Varies(person.ExtraType) && person.ExtraPercent > 0) note = $" It is ₹ {Fmt.Money(check.Excess(person))} more than the extra worked out up to {Fmt.Date(check.AsOf)}.";
                else ModelState.AddModelError("", problem);
            }
        }
        if (!ModelState.IsValid) return await Page(new FundingPage { Entry = entry }, null);

        try { await Db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            ModelState.AddModelError("", "Could not save. The name may have been added by another user just now.");
            return await Page(new FundingPage { Entry = entry }, null);
        }
        return Back((entry.Returned ? $"₹ {Fmt.Money(entry.Amount)} returned to {person.PersonName} saved." : $"₹ {Fmt.Money(entry.Amount)} from {person.PersonName} saved.") + note);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteEntry(int id)
    {
        var t = await Db.FinanceTransactions.Include(x => x.FinancePerson).ThenInclude(p => p.Transactions).FirstOrDefaultAsync(x => x.Id == id && x.LayoutId == LayoutId);
        if (t == null) return NotFound();
        var check = await Check.StartAsync(Db, LayoutId, DateTime.Today, t.FinancePerson);
        var person = t.FinancePerson;
        Db.FinanceTransactions.Remove(t);
        person.Transactions.Remove(t);
        if (check.Problem() is { } problem) return Back(problem, true);
        await Db.SaveChangesAsync();
        return Back("Entry deleted.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> SavePerson(FundingPersonForm person)
    {
        var people = await People();
        var p = people.FirstOrDefault(x => x.Id == person.Id);
        if (p == null) return NotFound();
        var name = (person.Name ?? "").Trim();
        if (name.Length > 0 && SameName(people, name, p.Id)) ModelState.AddModelError("", $"{name} is already in the list.");
        int? partnerId = int.TryParse(person.Kind, out var n) ? n : null;
        if ((partnerId == null && person.Kind is not (FundingPersonForm.Borrowed or FundingPersonForm.Own)) || !await PartnerLedger.IsPartnerAsync(Db, LayoutId, partnerId))
            ModelState.AddModelError("", "Select whose money this is.");
        if (ModelState.IsValid)
        {
            var check = await Check.StartAsync(Db, LayoutId, DateTime.Today, p);
            p.PersonName = name;
            p.PartnerId = partnerId;
            p.IsOwn = person.Kind == FundingPersonForm.Own;
            (p.IsLender ? person.Terms : new FundingTerms()).CopyTo(p);
            p.Remarks = person.Remarks;
            if (check.Problem() is { } problem) ModelState.AddModelError("", problem);
        }
        if (!ModelState.IsValid) return await Page(new FundingPage { Person = person }, null);
        try { await Db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            ModelState.AddModelError("", "Could not save. Another person may already have this name.");
            return await Page(new FundingPage { Person = person }, null);
        }
        return Back("Saved.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeletePerson(int id)
    {
        var p = await Db.FinancePeople.Include(x => x.Transactions).FirstOrDefaultAsync(x => x.Id == id && x.LayoutId == LayoutId);
        if (p == null) return NotFound();
        if (p.Transactions.Count > 0) return Back($"{p.PersonName} has entries. Delete those entries first.", true);
        Db.FinancePeople.Remove(p);
        await Db.SaveChangesAsync();
        return Back("Deleted.");
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>
    /// A fund provider must not get back more than the borrowed money and the agreed extra (the owner or a partner may take out profit).
    /// Compares before and after a change: interest, profit and time move on their own, and that must not block other corrections.
    /// </summary>
    private class Check
    {
        private readonly Dictionary<FinancePerson, (decimal Excess, decimal ExtraPaid)> _before = new();
        private decimal _profit;
        public DateTime AsOf { get; private set; }

        public static async Task<Check> StartAsync(AppDbContext db, int layoutId, DateTime date, params FinancePerson[] people)
        {
            var c = new Check { _profit = (await PartnerLedger.SummaryAsync(db, layoutId)).ProfitBeforeExtra, AsOf = date > DateTime.Today ? date : DateTime.Today };
            foreach (var p in people.Where(p => p != null).Distinct()) c._before[p] = (c.Excess(p), p.ExtraPaid);
            return c;
        }

        public decimal Excess(FinancePerson p) => p.IsLender ? FundingLedger.Position(p, _profit, AsOf).Excess : 0;

        public string Problem()
        {
            // Interest or a profit share that only becomes less (for example after an earlier-dated return) is shown as paid in advance.
            var p = _before.Keys.FirstOrDefault(p => Excess(p) > _before[p].Excess && (!ExtraTypes.Varies(p.ExtraType) || p.ExtraPaid > _before[p].ExtraPaid));
            if (p == null) return null;
            var x = FundingLedger.Position(p, _profit, AsOf);
            return $"{p.PersonName}: ₹ {Fmt.Money(x.Excess)} would be more than agreed. Borrowed ₹ {Fmt.Money(p.TotalReceived)} + extra up to {Fmt.Date(AsOf)} ₹ {Fmt.Money(x.ExtraDue)}, but returned ₹ {Fmt.Money(p.TotalReturned)}{(p.PrincipalBalance > 0 ? $" (₹ {Fmt.Money(p.ExtraPaid)} of it as extra)" : "")}. If more extra was agreed, enter it first under Edit.";
        }
    }

    /// <summary>The earlier screen allowed both amounts in one entry.</summary>
    private static bool IsDouble(FinanceTransaction t) => t.AmountReceived > 0 && t.AmountReturned > 0;

    private static bool SameName(List<FinancePerson> people, string name, int exceptId) =>
        people.Any(p => p.Id != exceptId && string.Equals(p.PersonName.Trim(), name, StringComparison.OrdinalIgnoreCase));

    private IActionResult Back(string message, bool error = false)
    {
        TempData[error ? "Error" : "Message"] = message;
        return HttpContext.FromEntry() ? RedirectToAction("Index", "PaymentEntry") : RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> Page(FundingPage page, int? show)
    {
        Db.ChangeTracker.Clear();   // a refused change must not be shown
        var people = await People();
        var s = await PartnerLedger.SummaryAsync(Db, LayoutId);
        page.Income = s.Income;
        page.Expense = s.TotalExpense;
        page.Lenders = people.Where(p => p.IsLender).Select(p => FundingLedger.Position(p, s.ProfitBeforeExtra, DateTime.Today)).ToList();
        page.OwnPeople = people.Where(p => !p.IsLender).ToList();
        page.Filter = people.FirstOrDefault(p => p.Id == show);
        page.Entries = people.Where(p => page.Filter == null || p == page.Filter).SelectMany(p => p.Transactions).OrderByDescending(t => t.Date).ThenByDescending(t => t.Id).ToList();
        page.PartnerOptions = await PartnerLedger.OptionsAsync(Db, LayoutId);
        if (page.Person != null) page.Person.Since = people.First(p => p.Id == page.Person.Id).Transactions.Where(t => t.AmountReceived > 0).Min(t => (DateTime?)t.Date);
        return View("Index", page);
    }
}
