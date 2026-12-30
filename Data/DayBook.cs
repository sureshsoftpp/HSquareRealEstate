using HSquare.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Data;

/// <summary>One payment of the Day Book: money in or out, whatever page it was entered on.</summary>
public class DayEntry
{
    public DateTime Date { get; set; }
    public bool In { get; set; }
    /// <summary>Customer payment, Customer refund, Land owner payment, Expense, Agent commission, Borrowed money in / returned …</summary>
    public string Kind { get; set; }
    public string Who { get; set; }
    public string For { get; set; }
    public string Mode { get; set; }
    /// <summary>Always above zero; In says the direction.</summary>
    public decimal Amount { get; set; }
    /// <summary>The partner who collected or paid it personally, or null for the joint fund.</summary>
    public string Partner { get; set; }
    /// <summary>Where the entry can be opened.</summary>
    public string Link { get; set; }
    public int Order { get; set; }
}

/// <summary>All money entries of a layout for some days, from every payment page (the same entries as the Cash Book report, plus partners' own money).</summary>
public static class DayBook
{
    public const string CustomerPayment = "Customer payment", CustomerRefund = "Customer refund", Land = "Land owner payment", Expense = "Expense",
        Commission = "Agent commission", LoanIn = "Borrowed money in", LoanOut = "Borrowed money returned", OwnIn = "Own money in", OwnOut = "Own money out",
        PartnerIn = "Partner money in", PartnerOut = "Partner money out", Extra = "Interest / extra paid";

    public static async Task<List<DayEntry>> EntriesAsync(AppDbContext db, int layoutId, DateTime from, DateTime to, IUrlHelper url)
    {
        from = from.Date; to = to.Date;
        var list = new List<DayEntry>();

        foreach (var t in await db.CustomerTransactions.AsNoTracking().Include(t => t.Customer).Include(t => t.Plot).Include(t => t.Partner)
                     .Where(t => t.LayoutId == layoutId && t.Date >= from && t.Date <= to).ToListAsync())
        {
            var refund = t.Amount < 0;
            list.Add(new DayEntry
            {
                Date = t.Date, In = !refund, Kind = refund ? CustomerRefund : CustomerPayment, Who = t.Customer?.Name,
                For = Join(t.Plot == null ? null : "Plot " + t.Plot.Label, refund ? null : t.TransactionType, t.ReceiptCode), Mode = t.PaymentMode, Amount = Math.Abs(t.Amount), Partner = t.Partner?.Name,
                Link = refund && t.CancelledSaleId != null ? url.Action("Details", "Cancellations", new { id = t.CancelledSaleId }) : url.Action("Receipt", "CustomerTransactions", new { id = t.Id }),
                Order = refund ? 20 : 1
            });
        }
        var owner = await db.PropertyLayouts.AsNoTracking().Where(l => l.Id == layoutId).Select(l => l.OwnerName).FirstOrDefaultAsync();
        foreach (var o in await db.OwnerPayments.AsNoTracking().Include(o => o.Partner).Where(o => o.LayoutId == layoutId && o.Date >= from && o.Date <= to).ToListAsync())
            list.Add(new DayEntry
            {
                Date = o.Date, Kind = Land, Who = o.PaidTo ?? owner ?? "Land owner", For = Join(o.PaymentType, o.Remarks), Mode = o.PaymentMode, Amount = o.Amount, Partner = o.Partner?.Name,
                Link = url.Action("Edit", "OwnerPayments", new { id = o.Id }), Order = 11
            });
        foreach (var e in await db.Expenses.AsNoTracking().Include(e => e.Partner).Where(e => e.LayoutId == layoutId && e.Date >= from && e.Date <= to).ToListAsync())
            list.Add(new DayEntry
            {
                Date = e.Date, Kind = Expense, Who = e.Vendor ?? e.Category, For = Join(e.Description ?? (e.Vendor == null ? null : e.Category), e.ExpenseCode), Mode = e.PaymentMode, Amount = e.Amount, Partner = e.Partner?.Name,
                Link = url.Action("Edit", "Expenses", new { id = e.Id }), Order = 12
            });
        foreach (var p in await db.BrokerCommissionPayments.AsNoTracking().Include(p => p.Partner).Include(p => p.BrokerCommission.Broker).Include(p => p.BrokerCommission.Customer).Include(p => p.BrokerCommission.Plot)
                     .Where(p => p.LayoutId == layoutId && p.Date >= from && p.Date <= to).ToListAsync())
            list.Add(new DayEntry
            {
                Date = p.Date, Kind = Commission, Who = p.BrokerCommission.Broker?.Name, For = Join(p.BrokerCommission.Customer?.Name, p.BrokerCommission.Plot == null ? "All plots" : "Plot " + p.BrokerCommission.Plot.Label),
                Mode = p.PaymentMode, Amount = p.Amount, Partner = p.Partner?.Name, Link = url.Action("History", "BrokerCommissions", new { id = p.BrokerCommissionId }), Order = 13
            });
        foreach (var t in await db.FinanceTransactions.AsNoTracking().Include(t => t.FinancePerson).ThenInclude(p => p.Partner)
                     .Where(t => t.LayoutId == layoutId && t.Date >= from && t.Date <= to).ToListAsync())
        {
            var person = t.FinancePerson;
            var link = url.Action("Index", "ProjectFunding", new { edit = t.Id });
            if (t.AmountReceived != 0)
                list.Add(new DayEntry
                {
                    Date = t.Date, In = true, Kind = person?.PartnerId != null ? PartnerIn : person?.IsOwn == true ? OwnIn : LoanIn, Who = person?.PersonName, For = t.Remarks,
                    Mode = t.PaymentMode, Amount = t.AmountReceived, Link = link, Order = 2
                });
            if (t.AmountReturned != 0)
                list.Add(new DayEntry
                {
                    Date = t.Date, Kind = t.IsExtra ? Extra : person?.PartnerId != null ? PartnerOut : person?.IsOwn == true ? OwnOut : LoanOut, Who = person?.PersonName, For = t.Remarks,
                    Mode = t.PaymentMode, Amount = t.AmountReturned, Link = link, Order = 21
                });
        }
        return list.OrderBy(x => x.Date).ThenBy(x => !x.In).ThenBy(x => x.Order).ThenBy(x => x.Who).ToList();
    }

    private static string Join(params string[] parts) { var s = string.Join(" · ", parts.Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => p.Trim())); return s.Length == 0 ? null : s; }
}
