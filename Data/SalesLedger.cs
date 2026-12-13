using HSquare.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Data;

/// <summary>One allotted plot with its money position.</summary>
public class SaleLine
{
    public int SaleId { get; set; }
    public int? MappingId { get; set; }
    public int CustomerId { get; set; }
    public int PlotId { get; set; }
    public string PlotLabel { get; set; }
    public string PlotName { get; set; }
    public int LayoutId { get; set; }
    public string LayoutName { get; set; }
    public DateTime SaleDate { get; set; }
    public string CalculationType { get; set; }
    public decimal? Cent { get; set; }
    public decimal? RatePerCent { get; set; }
    public string Status { get; set; }
    public bool Active => Status != SalesLedger.Cancelled;
    /// <summary>Actual sale amount (0 once cancelled).</summary>
    public decimal Actual { get; set; }
    /// <summary>Receipts of this customer for this plot (refunds negative).</summary>
    public decimal Paid { get; set; }
    public decimal Pending => Active ? Actual - Paid : 0;

    /// <summary>The agreed price, also after the booking was cancelled.</summary>
    public decimal AgreedPrice { get; set; }
    public DateTime? SoldOn { get; set; }
    /// <summary>See PlotSale.Locked.</summary>
    public bool Locked { get; set; }
    public bool PriceLocked => Locked && AgreedPrice > 0;
    public bool PlanLocked => PriceLocked && Pending <= 0;

    public DateTime? RegistrationDate { get; set; }
    public bool Registered => RegistrationDate != null;
    public DateTime? NextDueDate { get; set; }
    public decimal? NextDueTotal { get; set; }

    // Cancelled bookings only.
    public DateTime? CancelledOn { get; set; }
    public string CancelReason { get; set; }
    public decimal CancelCharge { get; set; }
    public DateTime? RefundBy { get; set; }
    public string CancelledBy { get; set; }
    /// <summary>Already returned to the customer for this cancelled booking.</summary>
    public decimal Refunded { get; set; }
    /// <summary>Still to be returned: the money held, less the cancellation charge.</summary>
    public decimal RefundDue => Active ? 0 : Math.Max(0, Paid - CancelCharge);
    public bool RefundLate => RefundDue > 0 && RefundBy < DateTime.Today;
    public string RefundStatus => RefundDue > 0 ? (Refunded > 0 ? "Part refunded" : "To refund") : Refunded > 0 ? "Refunded" : "No refund";
}

/// <summary>Totals over a customer's active plots.</summary>
public class SaleTotals
{
    public SaleTotals(IEnumerable<SaleLine> lines)
    {
        Lines = lines.ToList();
        var active = Lines.Where(l => l.Active).ToList();
        Actual = active.Sum(l => l.Actual);
        Paid = active.Sum(l => l.Paid);
        Status = active.Count == 0 ? "Not Mapped" : active.All(l => l.Status == SalesLedger.Sold) ? SalesLedger.Sold : SalesLedger.InProgress;
    }
    public List<SaleLine> Lines { get; }
    public decimal Actual { get; }
    public decimal Paid { get; }
    public decimal Pending => Actual - Paid;
    public string Status { get; }
}

/// <summary>
/// The single place where actual / paid / pending amounts and plot statuses are derived from
/// Customer and Plot Mapping (PlotSale) and Customer Transactions.
/// </summary>
public static class SalesLedger
{
    public const string Available = "Available";
    public const string InProgress = "In Progress";
    public const string Sold = "Sold";
    public const string Cancelled = "Cancelled";

    /// <summary>Allotment rule: Sold once the full sale amount is received, otherwise In Progress.</summary>
    public static string StatusFor(decimal actual, decimal paid) => actual > 0 && paid >= actual ? Sold : InProgress;

    /// <summary>
    /// Divides a customer's receipts for one plot over the bookings of that plot (oldest first). Usually there is one. When the plot was cancelled and
    /// booked again by the same customer, each cancelled booking keeps its cancellation charge and the rest belongs to the current booking.
    /// </summary>
    private static Dictionary<int, decimal> Split(List<PlotSale> bookings, decimal paid)
    {
        var holder = bookings.LastOrDefault(s => s.Status != Cancelled) ?? bookings.Last();
        var result = new Dictionary<int, decimal>();
        foreach (var s in bookings.Where(s => s != holder))
        {
            result[s.Id] = Math.Clamp(s.CancelCharge ?? 0, 0, Math.Max(0, paid));
            paid -= result[s.Id];
        }
        result[holder.Id] = paid;
        return result;
    }

    /// <param name="excludeTransactionId">Leave this receipt out of the paid amount (when it is being edited).</param>
    public static async Task<List<SaleLine>> LinesAsync(AppDbContext db, int? layoutId = null, int? customerId = null, int? excludeTransactionId = null)
    {
        var sales = db.PlotSales.AsNoTracking();
        var receipts = db.CustomerTransactions.AsNoTracking().Where(t => t.PlotId != null);
        if (layoutId.HasValue) { sales = sales.Where(s => s.LayoutId == layoutId); receipts = receipts.Where(t => t.LayoutId == layoutId); }
        if (customerId.HasValue) { sales = sales.Where(s => s.CustomerId == customerId); receipts = receipts.Where(t => t.CustomerId == customerId); }
        if (excludeTransactionId.HasValue) receipts = receipts.Where(t => t.Id != excludeTransactionId);

        var paid = (await receipts.GroupBy(t => new { t.CustomerId, t.PlotId }).Select(g => new { g.Key.CustomerId, g.Key.PlotId, Amount = g.Sum(t => t.Amount) }).ToListAsync())
            .ToDictionary(x => (x.CustomerId, x.PlotId.Value), x => x.Amount);
        var refunded = await receipts.Where(t => t.CancelledSaleId != null).GroupBy(t => t.CancelledSaleId.Value).Select(g => new { g.Key, Amount = -g.Sum(t => t.Amount) }).ToDictionaryAsync(x => x.Key, x => x.Amount);
        var rows = await sales.Include(s => s.Plot).ThenInclude(p => p.Layout).OrderBy(s => s.Id).ToListAsync();

        var result = new List<SaleLine>();
        foreach (var group in rows.GroupBy(s => (s.CustomerId, s.PlotId)))
        {
            var shares = Split(group.ToList(), paid.GetValueOrDefault(group.Key));
            foreach (var s in group)
                result.Add(new SaleLine
                {
                    SaleId = s.Id, MappingId = s.MappingId, CustomerId = s.CustomerId, PlotId = s.PlotId,
                    PlotLabel = s.Plot.Label, PlotName = s.Plot.PlotName, LayoutId = s.LayoutId, LayoutName = s.Plot.Layout.Name,
                    SaleDate = s.SaleDate, CalculationType = s.CalculationType, Cent = s.Cent ?? s.Plot.Cent, RatePerCent = s.RatePerCent, Status = s.Status ?? InProgress,
                    RegistrationDate = s.RegistrationDate, NextDueDate = s.NextDueDate, NextDueTotal = s.NextDueTotal,
                    Actual = s.Status == Cancelled ? 0 : s.NegotiatedPrice,
                    AgreedPrice = s.NegotiatedPrice, SoldOn = s.SoldOn, Locked = s.Locked,
                    Paid = shares[s.Id],
                    CancelledOn = s.CancelledOn, CancelReason = s.CancelReason, CancelCharge = s.CancelCharge ?? 0, RefundBy = s.RefundBy, CancelledBy = s.CancelledBy,
                    Refunded = refunded.GetValueOrDefault(s.Id)
                });
        }
        return result.OrderBy(l => l.SaleId).ToList();
    }

    /// <summary>
    /// Brings the plot (and allotment) statuses in step with the saved mappings and receipts and saves them.
    /// Call after SaveChanges, inside the same transaction. Statuses set by hand on free plots (On Hold, Reserved…) are kept.
    /// </summary>
    public static async Task RefreshPlotsAsync(AppDbContext db, IEnumerable<int> plotIds)
    {
        var ids = plotIds.Distinct().ToList();
        if (ids.Count == 0) return;
        var plots = await db.Plots.Where(p => ids.Contains(p.Id)).ToListAsync();
        var sales = await db.PlotSales.Where(s => ids.Contains(s.PlotId)).OrderBy(s => s.Id).ToListAsync();
        var receipts = await db.CustomerTransactions.Where(t => t.PlotId != null && ids.Contains(t.PlotId.Value))
            .GroupBy(t => new { t.PlotId, t.CustomerId }).Select(g => new { g.Key.PlotId, g.Key.CustomerId, Amount = g.Sum(t => t.Amount) }).ToListAsync();

        foreach (var plot in plots)
        {
            var sale = sales.LastOrDefault(s => s.PlotId == plot.Id && s.Status != Cancelled);
            if (sale != null)
            {
                var paid = receipts.Where(r => r.PlotId == plot.Id && r.CustomerId == sale.CustomerId).Sum(r => r.Amount);
                var own = Split(sales.Where(s => s.PlotId == plot.Id && s.CustomerId == sale.CustomerId).ToList(), paid)[sale.Id];
                plot.Status = sale.Status = StatusFor(sale.NegotiatedPrice, own);
                if (sale.Status == Sold) sale.SoldOn ??= DateTime.Today;
            }
            else if (plot.Status is not ("Reserved" or "On Hold" or Cancelled)) plot.Status = Available;
        }
        await db.SaveChangesAsync();
    }

    /// <summary>Saves, then refreshes the plot statuses and the customer's agent commission, as one unit. False = nothing was saved.</summary>
    public static async Task<bool> CommitAsync(AppDbContext db, int layoutId, IEnumerable<int> plotIds, int customerId)
    {
        var ids = plotIds.ToList();
        await using var tx = await db.Database.BeginTransactionAsync();
        try
        {
            await db.SaveChangesAsync();
            await RefreshPlotsAsync(db, ids);
            await CommissionLedger.RefreshAsync(db, layoutId, customerId);
            await tx.CommitAsync();
            return true;
        }
        catch (DbUpdateException) { return false; }
    }
}
