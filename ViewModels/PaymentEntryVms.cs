using HSquare.Web.Data;
using HSquare.Web.Models;

namespace HSquare.Web.ViewModels;

public class PaymentEntryPage
{
    public const string Agent = "agent", Refund = "refund";
    /// <summary>Agent or Refund: the list to choose from is open.</summary>
    public string Pay { get; set; }
    /// <summary>Agent commissions with something pending.</summary>
    public List<CommissionRow> Commissions { get; set; } = new();
    /// <summary>Cancelled bookings with money still to refund.</summary>
    public List<BookingRow> Refunds { get; set; } = new();
    public List<DayEntry> Today { get; set; } = new();
    public List<CustomerTransaction> SavedReceipts { get; set; } = new();
}

public class DayBookPage
{
    public DateTime Date { get; set; }
    public List<DayEntry> Entries { get; set; } = new();
    public decimal In => Entries.Where(e => e.In).Sum(e => e.Amount);
    public decimal Out => Entries.Where(e => !e.In).Sum(e => e.Amount);
    /// <summary>Totals per payment mode, money in and out.</summary>
    public List<(string Mode, decimal In, decimal Out)> ByMode => Entries.GroupBy(e => string.IsNullOrWhiteSpace(e.Mode) ? "Mode not given" : e.Mode)
        .Select(g => (g.Key, g.Where(e => e.In).Sum(e => e.Amount), g.Where(e => !e.In).Sum(e => e.Amount))).OrderByDescending(x => x.Item2 + x.Item3).ToList();
}
