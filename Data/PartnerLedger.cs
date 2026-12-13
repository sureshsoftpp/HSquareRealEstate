using HSquare.Web.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Data;

/// <summary>One money entry of a layout that matters to the partners.</summary>
public class PartnerEntry
{
    public const string Receipt = "Customer receipt", Expense = "Expense", Land = "Land payment", Commission = "Agent commission", Funding = "Partner money";

    public string Kind { get; set; }
    public int Id { get; set; }
    public DateTime Date { get; set; }
    public string Details { get; set; }
    /// <summary>The name typed as "Paid by" / "Received by".</summary>
    public string Person { get; set; }
    public string Mode { get; set; }
    /// <summary>Receipts: refunds are negative. Partner money: money taken out is negative.</summary>
    public decimal Amount { get; set; }
    /// <summary>Null = joint fund.</summary>
    public int? PartnerId { get; set; }

    public bool IsCost => Kind is Expense or Land or Commission;
    /// <summary>What the partner put into the project with this entry...</summary>
    public decimal PaidByPartner => IsCost || (Kind == Funding && Amount > 0) ? Amount : 0;
    /// <summary>...and what the partner got out of it.</summary>
    public decimal ReceivedByPartner => Kind == Receipt ? Amount : Kind == Funding && Amount < 0 ? -Amount : 0;
}

public class PartnerPosition
{
    public Partner Partner { get; set; }
    public decimal SharePercent { get; set; }
    public decimal IncomeShare { get; set; }
    public decimal ExpenseShare { get; set; }
    public decimal NetShare => IncomeShare - ExpenseShare;
    public decimal Paid { get; set; }
    public decimal Received { get; set; }
    /// <summary>Above zero: the project owes the partner. Below zero: the partner owes the project.</summary>
    public decimal Balance => NetShare + Paid - Received;
}

public class PartnershipSummary
{
    public decimal Income { get; set; }
    public List<(string Name, decimal Amount)> Expenses { get; set; } = new();
    public decimal TotalExpense => Expenses.Sum(e => e.Amount);
    public decimal Net => Income - TotalExpense;
    /// <summary>Interest / profit share paid to fund providers; included in the expenses.</summary>
    public decimal ExtraPaid { get; set; }
    public decimal ProfitBeforeExtra => Net + ExtraPaid;
    /// <summary>Loans from people who are not partners: received and not yet returned.</summary>
    public decimal LoansToReturn { get; set; }
    /// <summary>Own money that is not linked to a partner, so it is missing in the balances.</summary>
    public List<(string Name, decimal Amount)> UnlinkedOwn { get; set; } = new();
    public List<PartnerPosition> Partners { get; set; } = new();
    public List<PartnerEntry> Entries { get; set; } = new();
}

/// <summary>The single place where the partners' shares and balances of a layout are worked out, always from the recorded entries.</summary>
public static class PartnerLedger
{
    public const string JointFund = "Joint fund";

    /// <summary>The partners of a layout, for the "Paid from" / "Kept by" lists. Empty when the layout has no partnership.</summary>
    public static async Task<SelectList> OptionsAsync(AppDbContext db, int layoutId) => new(
        await db.LayoutPartners.AsNoTracking().Where(x => x.LayoutId == layoutId).OrderBy(x => x.Partner.Name).Select(x => new { x.PartnerId, x.Partner.Name }).ToListAsync(), "PartnerId", "Name");

    public static async Task<bool> IsPartnerAsync(AppDbContext db, int layoutId, int? partnerId) =>
        partnerId == null || await db.LayoutPartners.AnyAsync(x => x.LayoutId == layoutId && x.PartnerId == partnerId);

    public static async Task<string> NameAsync(AppDbContext db, int? partnerId) =>
        partnerId == null ? null : await db.Partners.Where(p => p.Id == partnerId).Select(p => p.Name).FirstOrDefaultAsync();

    public static async Task<PartnershipSummary> SummaryAsync(AppDbContext db, int layoutId)
    {
        var entries = new List<PartnerEntry>();
        entries.AddRange(await db.CustomerTransactions.AsNoTracking().Where(t => t.LayoutId == layoutId).Select(t => new PartnerEntry
        {
            Kind = PartnerEntry.Receipt, Id = t.Id, Date = t.Date, Amount = t.Amount, PartnerId = t.PartnerId, Person = t.ReceivedBy, Mode = t.PaymentMode,
            Details = t.Customer.Name + (t.TransactionType == null ? "" : " / " + t.TransactionType) + (t.ReceiptCode == null ? "" : " / " + t.ReceiptCode)
        }).ToListAsync());
        entries.AddRange(await db.Expenses.AsNoTracking().Where(e => e.LayoutId == layoutId).Select(e => new PartnerEntry
        {
            Kind = PartnerEntry.Expense, Id = e.Id, Date = e.Date, Amount = e.Amount, PartnerId = e.PartnerId, Person = e.PaidBy, Mode = e.PaymentMode,
            Details = (e.Description ?? e.Category ?? "") + (e.Vendor == null ? "" : " / " + e.Vendor)
        }).ToListAsync());
        entries.AddRange(await db.OwnerPayments.AsNoTracking().Where(o => o.LayoutId == layoutId).Select(o => new PartnerEntry
        {
            Kind = PartnerEntry.Land, Id = o.Id, Date = o.Date, Amount = o.Amount, PartnerId = o.PartnerId, Person = o.PaidBy, Mode = o.PaymentMode,
            Details = (o.PaymentType ?? "") + (o.PaidTo == null ? "" : " / " + o.PaidTo)
        }).ToListAsync());
        entries.AddRange(await db.BrokerCommissionPayments.AsNoTracking().Where(p => p.LayoutId == layoutId).Select(p => new PartnerEntry
        {
            Kind = PartnerEntry.Commission, Id = p.Id, Date = p.Date, Amount = p.Amount, PartnerId = p.PartnerId, Mode = p.PaymentMode, Details = p.BrokerCommission.Broker.Name
        }).ToListAsync());

        var people = await db.FinancePeople.AsNoTracking().Include(p => p.Transactions).Where(p => p.LayoutId == layoutId).ToListAsync();
        foreach (var p in people.Where(p => p.PartnerId != null))
            foreach (var t in p.Transactions)
            {
                if (t.AmountReceived != 0) entries.Add(new PartnerEntry { Kind = PartnerEntry.Funding, Id = t.Id, Date = t.Date, Amount = t.AmountReceived, PartnerId = p.PartnerId, Person = p.PersonName, Mode = t.PaymentMode, Details = "Paid in" + (t.Remarks == null ? "" : " / " + t.Remarks) });
                if (t.AmountReturned != 0) entries.Add(new PartnerEntry { Kind = PartnerEntry.Funding, Id = t.Id, Date = t.Date, Amount = -t.AmountReturned, PartnerId = p.PartnerId, Person = p.PersonName, Mode = t.PaymentMode, Details = "Paid out" + (t.Remarks == null ? "" : " / " + t.Remarks) });
            }
        var lenders = people.Where(p => p.IsLender).ToList();

        decimal Total(string kind) => entries.Where(e => e.Kind == kind).Sum(e => e.Amount);
        var s = new PartnershipSummary
        {
            Entries = entries.OrderBy(e => e.Date).ThenBy(e => e.Kind).ThenBy(e => e.Id).ToList(),
            Income = Total(PartnerEntry.Receipt),
            Expenses = { ("Expenses", Total(PartnerEntry.Expense)), ("Land payments to owner", Total(PartnerEntry.Land)), ("Agent commission paid", Total(PartnerEntry.Commission)), ("Extra paid on loans", lenders.Sum(p => p.ExtraPaid)) },
            ExtraPaid = lenders.Sum(p => p.ExtraPaid),
            LoansToReturn = lenders.Sum(p => p.PrincipalBalance),
            UnlinkedOwn = people.Where(p => p.PartnerId == null && p.IsOwn && p.NetHeld != 0).Select(p => (p.PersonName, p.NetHeld)).ToList()
        };

        // Largest share first; the last partner takes the rounding difference, so the parts always add up.
        var shares = await db.LayoutPartners.AsNoTracking().Include(x => x.Partner).Where(x => x.LayoutId == layoutId).OrderByDescending(x => x.SharePercent).ThenBy(x => x.Partner.Name).ToListAsync();
        decimal incomeLeft = s.Income, expenseLeft = s.TotalExpense;
        for (var i = 0; i < shares.Count; i++)
        {
            var last = i == shares.Count - 1;
            var own = entries.Where(e => e.PartnerId == shares[i].PartnerId).ToList();
            var p = new PartnerPosition
            {
                Partner = shares[i].Partner, SharePercent = shares[i].SharePercent,
                IncomeShare = last ? incomeLeft : Part(s.Income, shares[i].SharePercent),
                ExpenseShare = last ? expenseLeft : Part(s.TotalExpense, shares[i].SharePercent),
                Paid = own.Sum(e => e.PaidByPartner), Received = own.Sum(e => e.ReceivedByPartner)
            };
            incomeLeft -= p.IncomeShare;
            expenseLeft -= p.ExpenseShare;
            s.Partners.Add(p);
        }
        return s;
    }

    private static decimal Part(decimal amount, decimal percent) => Math.Round(amount * percent / 100m, 2, MidpointRounding.AwayFromZero);
}
