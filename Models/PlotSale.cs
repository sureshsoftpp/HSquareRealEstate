using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HSquare.Web.Models;

/// <summary>One plot allotted to one customer: the detail row of a <see cref="CustomerPlotMapping"/>.</summary>
public class PlotSale : IEntity
{
    public const string CentBased = "Cent";
    public const string FixedAmount = "Fixed";

    public int Id { get; set; }

    public int? MappingId { get; set; }
    public CustomerPlotMapping Mapping { get; set; }

    /// <summary>PlotId while the allotment is active, null once cancelled. Uniquely indexed, so a plot can never have two active customers.</summary>
    public int? ActivePlotId { get; set; }

    /// <summary>"Cent" = Cent x RatePerCent; "Fixed" = the amount is entered directly.</summary>
    [StringLength(20)]
    public string CalculationType { get; set; }
    [Column(TypeName = "decimal(18,3)")]
    public decimal? Cent { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal? RatePerCent { get; set; }

    public int LayoutId { get; set; }

    public int PlotId { get; set; }
    public int CustomerId { get; set; }
    [Column(TypeName = "date")]
    [DataType(DataType.Date)]
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
    public DateTime SaleDate { get; set; } = DateTime.Today;
    /// <summary>Actual sale amount.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal NegotiatedPrice { get; set; }
    [StringLength(100)]
    public string Status { get; set; }
    [StringLength(500)]
    public string Remarks { get; set; }

    /// <summary>When the plot was registered to the customer. Null = not registered.</summary>
    [Column(TypeName = "date")]
    public DateTime? RegistrationDate { get; set; }

    /// <summary>The next payment date agreed with the customer, for a plot without a payment plan. See DueLedger.SetNext.</summary>
    [Column(TypeName = "date")]
    public DateTime? NextDueDate { get; set; }
    /// <summary>What must be paid in total by <see cref="NextDueDate"/> (paid before + the next amount), so receipts reduce it by themselves. Null = the full sale amount.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal? NextDueTotal { get; set; }

    public Plot Plot { get; set; }
    public Customer Customer { get; set; }
}
