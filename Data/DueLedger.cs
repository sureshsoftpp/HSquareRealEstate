using HSquare.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Data;

/// <summary>One due amount of a plot with what is already paid of it.</summary>
public class DueItem
{
    /// <summary>Null = no date agreed yet.</summary>
    public DateTime? DueDate { get; set; }
    public decimal Amount { get; set; }
    public decimal Paid { get; set; }
    public decimal Balance => Amount - Paid;
    public string Remarks { get; set; }
}

/// <summary>An allotted plot with its due dates.</summary>
public class PlotDues
{
    public SaleLine Line { get; set; }
    public Customer Customer { get; set; }
    public DateTime? Start { get; set; }
    public DateTime? End { get; set; }
    /// <summary>The saved payment plan.</summary>
    public List<PlotInstallment> Plan { get; set; } = new();
    /// <summary>Plan + the rest on the agreement end date, oldest first.</summary>
    public List<DueItem> Items { get; set; } = new();
    public DateTime Today { get; set; }

    public IEnumerable<DueItem> OverdueItems => Items.Where(i => i.Balance > 0 && i.DueDate < Today);
    public decimal Overdue => OverdueItems.Sum(i => i.Balance);
    public DateTime? OverdueSince => OverdueItems.FirstOrDefault()?.DueDate;
    public int DaysLate => OverdueSince is { } d ? (Today - d).Days : 0;
    /// <summary>The next amount that is not late yet.</summary>
    public DueItem Next => Items.FirstOrDefault(i => i.Balance > 0 && i.DueDate >= Today);
    /// <summary>Pending amount without any due date.</summary>
    public decimal NoDate => Items.Where(i => i.DueDate == null).Sum(i => i.Balance);
    public bool PlanTooHigh => Plan.Sum(p => p.Amount) > Line.Actual;
    public bool PlanOutsideAgreement => Plan.Any(p => p.DueDate < Start || p.DueDate > End);
}

/// <summary>
/// The single place where overdue and coming payments are worked out. Nothing is stored, so it follows every receipt, refund and price change.
/// Rules: receipts pay the oldest due date first. The due dates are those of the payment plan or, without a plan, the next payment date.
/// What they do not cover is due on the agreement end date.
/// An amount is overdue from the day after its due date. Cancelled allotments have no dues.
/// </summary>
public static class DueLedger
{
    public static async Task<List<PlotDues>> PlotsAsync(AppDbContext db, int layoutId, int? customerId = null, int? saleId = null, int? excludeTransactionId = null)
    {
        var lines = (await SalesLedger.LinesAsync(db, layoutId, customerId, excludeTransactionId)).Where(l => l.Active && (saleId == null || l.SaleId == saleId)).ToList();
        var mappings = await db.CustomerPlotMappings.AsNoTracking().Include(m => m.Customer).Where(m => m.LayoutId == layoutId).ToDictionaryAsync(m => m.Id);
        var plans = (await db.PlotInstallments.AsNoTracking().Where(i => i.PlotSale.LayoutId == layoutId && i.PlotSale.Status != SalesLedger.Cancelled).ToListAsync()).ToLookup(i => i.PlotSaleId);

        return lines.Where(l => l.MappingId.HasValue).Select(l =>
        {
            var m = mappings[l.MappingId.Value];
            var plan = plans[l.SaleId].OrderBy(i => i.DueDate).ThenBy(i => i.Id).ToList();
            return new PlotDues
            {
                Line = l, Customer = m.Customer, Start = m.AgreementStart, End = m.AgreementEnd, Plan = plan, Today = DateTime.Today,
                Items = Items(l, plan, m.AgreementEnd)
            };
        }).ToList();
    }

    /// <summary>All payments due from today up to <paramref name="days"/> days ahead, the nearest first.</summary>
    public static List<(PlotDues Plot, DueItem Item)> Coming(IEnumerable<PlotDues> plots, int days) =>
        plots.SelectMany(p => p.Items.Where(i => i.Balance > 0 && i.DueDate >= p.Today && i.DueDate <= p.Today.AddDays(days)).Select(i => (p, i)))
            .OrderBy(x => x.i.DueDate).ThenBy(x => x.p.Customer.Name).ToList();

    /// <summary>Sets the next payment date of a plot without a plan, or clears it when the date is null. Returns why it cannot be done, or null.</summary>
    /// <param name="paid">Paid for this plot so far, including a receipt that is being saved now.</param>
    /// <param name="amount">Null = the whole pending amount.</param>
    public static string SetNext(PlotSale sale, decimal paid, DateTime? date, decimal? amount)
    {
        var pending = sale.NegotiatedPrice - paid;
        if (date == null)
        {
            if (amount != null) return "Enter the next payment due date, or leave the next amount empty.";
            sale.NextDueDate = null;
            sale.NextDueTotal = null;
            return null;
        }
        if (date.Value.Year is < 2000 or > 2100) return "Please check the year of the next payment due date.";
        if (sale.NegotiatedPrice <= 0) return "This plot has no sale amount, so a next payment cannot be set. Enter the sale amount in Customer and Plot Mapping first.";
        if (pending <= 0) return "Nothing is pending for this plot, so leave the next payment empty.";
        if (amount is { } a && (a <= 0 || decimal.Round(a, 2) != a)) return "The next amount must be greater than zero (up to 2 decimals).";
        if (amount > pending) return $"The next amount is more than the pending amount (₹ {Fmt.Money(pending)}).";
        sale.NextDueDate = date.Value.Date;
        sale.NextDueTotal = amount == null || amount == pending ? null : paid + amount;
        return null;
    }

    private static List<DueItem> Items(SaleLine line, List<PlotInstallment> plan, DateTime? agreementEnd)
    {
        decimal actual = line.Actual, paid = line.Paid;
        // The next payment date works as a plan with one payment. A date after the agreement end is an extension, so the rest is not due before it.
        if (plan.Count == 0 && line.NextDueDate is { } next)
        {
            plan = new() { new PlotInstallment { DueDate = next, Amount = line.NextDueTotal ?? actual, Remarks = "Next payment" } };
            if (agreementEnd < next) agreementEnd = next;
        }
        var items = new List<DueItem>();
        var rest = actual;
        foreach (var p in plan.OrderBy(p => p.DueDate).ThenBy(p => p.Id))
        {
            var amount = Math.Min(p.Amount, rest);   // the price may have been lowered after the plan was made
            if (amount <= 0) break;
            items.Add(new DueItem { DueDate = p.DueDate, Amount = amount, Remarks = p.Remarks });
            rest -= amount;
        }
        if (rest > 0) items.Add(new DueItem { DueDate = agreementEnd, Amount = rest, Remarks = items.Count > 0 ? "Balance" : "Full amount" });

        items = items.OrderBy(i => i.DueDate ?? DateTime.MaxValue).ToList();
        foreach (var i in items)
        {
            i.Paid = Math.Clamp(paid, 0, i.Amount);
            paid -= i.Paid;
        }
        return items;
    }
}
