using System.ComponentModel.DataAnnotations;
using HSquare.Web.Data;
using HSquare.Web.Models;

namespace HSquare.Web.ViewModels;

/// <summary>A booking with its customer, in the cancellation and refund lists.</summary>
public class BookingRow
{
    public SaleLine Line { get; set; }
    public Customer Customer { get; set; }
}

public class CancelForm
{
    public DateTime? Date { get; set; }
    [StringLength(300, ErrorMessage = "Keep the reason under 300 characters.")]
    public string Reason { get; set; }
    /// <summary>Empty = nothing is kept.</summary>
    public decimal? Charge { get; set; }
    public DateTime? RefundBy { get; set; }
}

/// <summary>Cancel a booking, or a cancelled booking with its refunds.</summary>
public class CancelPage : BookingRow
{
    public CancelForm Form { get; set; } = new();
    public List<CustomerTransaction> Refunds { get; set; } = new();
    /// <summary>What happens to the agent's commission, or null without one.</summary>
    public string AgentNote { get; set; }
    /// <summary>The same customer has booked the plot again, so the money left moved to the new booking.</summary>
    public bool BookedAgain { get; set; }
}

public class RefundForm
{
    public DateTime? Date { get; set; } = DateTime.Today;
    public decimal? Amount { get; set; }
    [StringLength(100)] public string PaymentMode { get; set; }
    [StringLength(100)] public string Reference { get; set; }
    /// <summary>The partner who pays the refund. Null = joint fund.</summary>
    public int? PartnerId { get; set; }
    [StringLength(150)] public string PaidBy { get; set; }
    [StringLength(500)] public string Remarks { get; set; }
}

public class RefundPage : BookingRow
{
    public RefundForm Form { get; set; } = new();
}

/// <summary>The Cancellation &amp; Refunds page, in three tabs.</summary>
public class CancellationList
{
    public const string All = "cancelled", ToRefund = "due", Refunded = "paid";

    public string Show { get; set; } = All;
    /// <summary>Every cancelled booking of the layout, the latest first.</summary>
    public List<BookingRow> Cancelled { get; set; } = new();
    /// <summary>Cancelled bookings with money still to return: promised date first.</summary>
    public List<BookingRow> Due { get; set; } = new();
    /// <summary>Every refund of the layout, the latest first.</summary>
    public List<CustomerTransaction> Paid { get; set; } = new();
    public decimal Charges { get; set; }
}
