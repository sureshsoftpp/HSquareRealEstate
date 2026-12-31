using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HSquare.Web.Models;

/// <summary>Commission due to a broker, for one plot or for all plots of a customer in a layout.</summary>
public class BrokerCommission : IEntity
{
    public const string PerPlot = "Plot";
    public const string PerCustomer = "Customer";
    public const string Percentage = "Percentage";
    public const string Fixed = "Fixed";
    /// <summary>₹ per cent of plot area: the plots' cent × Rate.</summary>
    public const string PerCent = "PerCent";

    public int Id { get; set; }
    public int LayoutId { get; set; }

    /// <summary>"Plot" = this plot sale only; "Customer" = all active plots of the customer in the layout.</summary>
    [StringLength(20)]
    public string Basis { get; set; } = PerPlot;
    /// <summary>Set for a per-plot commission only.</summary>
    public int? PlotSaleId { get; set; }
    public int? PlotId { get; set; }
    public int CustomerId { get; set; }
    public int BrokerId { get; set; }

    [Required, StringLength(20)] public string CommissionType { get; set; } = Percentage;
    /// <summary>Percent of the sale amount, ₹ per cent, or the fixed amount. For a shared commission: this agent's part.</summary>
    [Column(TypeName = "decimal(18,2)")] public decimal Rate { get; set; }
    /// <summary>Actual commission. Kept in step with the sale amounts by CommissionLedger.</summary>
    [Column(TypeName = "decimal(18,2)")] public decimal CommissionAmount { get; set; }
    /// <summary>Sum of Payments. Kept in step by CommissionLedger.</summary>
    [Column(TypeName = "decimal(18,2)")] public decimal PaidAmount { get; set; }
    [StringLength(500)] public string Remarks { get; set; }

    /// <summary>Form only, when adding: a second agent who shares the commission equally. Each agent gets an own commission.</summary>
    [NotMapped] public int? ShareWithId { get; set; }

    [NotMapped] public decimal PendingAmount => CommissionAmount - PaidAmount;
    [NotMapped] public bool IsPerCustomer => Basis == PerCustomer;
    [NotMapped] public string PaymentStatus =>
        PendingAmount < 0 ? "Overpaid" : PendingAmount == 0 ? (PaidAmount > 0 ? "Paid" : "Nothing due") : PaidAmount > 0 ? "Part paid" : "Not paid";

    public PlotSale PlotSale { get; set; }
    public Plot Plot { get; set; }
    public Customer Customer { get; set; }
    public Broker Broker { get; set; }
    public ICollection<BrokerCommissionPayment> Payments { get; set; }
}
