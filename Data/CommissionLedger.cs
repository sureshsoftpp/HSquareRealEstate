using HSquare.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Data;

/// <summary>A commission with the plots it covers and the customer's own payment position on them.</summary>
public class CommissionRow
{
    public BrokerCommission Commission { get; set; }
    public string LayoutName { get; set; }
    public List<SaleLine> Plots { get; set; }
    public decimal SaleAmount => Plots.Sum(p => p.Actual);
    public decimal CustomerPaid => Plots.Where(p => p.Active).Sum(p => p.Paid);
    public decimal CustomerPending => Plots.Sum(p => p.Pending);
    public string PlotText => Plots.Count == 0 ? "no active plots" : string.Join(", ", Plots.Select(p => p.PlotLabel + (p.Active ? "" : " (cancelled)")));

    /// <summary>Actual and paid commission per plot. A customer commission is split by sale amount; the last plot takes the rounding difference.</summary>
    public List<CommissionShare> Shares()
    {
        var result = new List<CommissionShare>();
        decimal actualLeft = Commission.CommissionAmount, paidLeft = Commission.PaidAmount, total = SaleAmount;
        for (var i = 0; i < Plots.Count; i++)
        {
            var part = total > 0 ? Plots[i].Actual / total : 1m / Plots.Count;
            var last = i == Plots.Count - 1;
            var share = new CommissionShare
            {
                Plot = Plots[i],
                Actual = last ? actualLeft : Math.Round(Commission.CommissionAmount * part, 2),
                Paid = last ? paidLeft : Math.Round(Commission.PaidAmount * part, 2)
            };
            actualLeft -= share.Actual;
            paidLeft -= share.Paid;
            result.Add(share);
        }
        return result;
    }
}

public class CommissionShare
{
    public SaleLine Plot { get; set; }
    public decimal Actual { get; set; }
    public decimal Paid { get; set; }
    public decimal Pending => Actual - Paid;
}

/// <summary>The single place where commission amounts are worked out from the sale amounts and the recorded commission payments.</summary>
public static class CommissionLedger
{
    /// <param name="sales">Plots covered by the commission. A cancelled plot earns no commission.</param>
    public static decimal AmountFor(string type, decimal rate, IEnumerable<SaleLine> sales)
    {
        var active = sales.Where(s => s.Active).ToList();
        if (active.Count == 0) return 0;
        return type switch
        {
            BrokerCommission.Percentage => Math.Round(active.Sum(s => s.Actual) * rate / 100m, 2, MidpointRounding.AwayFromZero),
            BrokerCommission.PerCent => Math.Round(active.Sum(s => s.Cent ?? 0) * rate, 2, MidpointRounding.AwayFromZero),
            _ => rate
        };
    }

    /// <summary>The agreed terms, short: "2%", "₹ 15,000.00 per cent", "Fixed ₹ 50,000.00".</summary>
    public static string Terms(BrokerCommission c) => c.CommissionType switch
    {
        BrokerCommission.Percentage => Fmt.Num(c.Rate) + "%",
        BrokerCommission.PerCent => "₹ " + Fmt.Money(c.Rate) + " per cent",
        _ => "Fixed ₹ " + Fmt.Money(c.Rate)
    };

    private static List<SaleLine> Covered(BrokerCommission c, IEnumerable<SaleLine> sales) => c.IsPerCustomer
        ? sales.Where(s => s.LayoutId == c.LayoutId && s.CustomerId == c.CustomerId && s.Active).ToList()
        : sales.Where(s => s.SaleId == c.PlotSaleId).ToList();

    public static async Task<List<CommissionRow>> RowsAsync(AppDbContext db, int? layoutId = null, int? brokerId = null, int? id = null)
    {
        var q = db.BrokerCommissions.AsNoTracking().Include(c => c.Broker).Include(c => c.Customer).AsQueryable();
        if (layoutId.HasValue) q = q.Where(c => c.LayoutId == layoutId);
        if (brokerId.HasValue) q = q.Where(c => c.BrokerId == brokerId);
        if (id.HasValue) q = q.Where(c => c.Id == id);
        var commissions = await q.OrderBy(c => c.Customer.Name).ThenBy(c => c.Id).ToListAsync();
        var sales = await SalesLedger.LinesAsync(db, layoutId);
        var layouts = await db.PropertyLayouts.AsNoTracking().ToDictionaryAsync(l => l.Id, l => l.Name);
        return commissions.Select(c => new CommissionRow { Commission = c, LayoutName = layouts[c.LayoutId], Plots = Covered(c, sales) }).ToList();
    }

    /// <summary>
    /// Recalculates and saves a customer's commissions in a layout: the amount from the current sale amounts, the paid amount
    /// from the recorded payments. Call after SaveChanges, inside the same transaction.
    /// </summary>
    public static async Task RefreshAsync(AppDbContext db, int layoutId, int customerId)
    {
        var commissions = await db.BrokerCommissions.Include(c => c.Payments).Where(c => c.LayoutId == layoutId && c.CustomerId == customerId).ToListAsync();
        if (commissions.Count == 0) return;
        var sales = await SalesLedger.LinesAsync(db, layoutId, customerId);
        foreach (var c in commissions)
        {
            c.CommissionAmount = AmountFor(c.CommissionType, c.Rate, Covered(c, sales));
            c.PaidAmount = c.Payments.Sum(p => p.Amount);
        }
        await db.SaveChangesAsync();
    }
}
