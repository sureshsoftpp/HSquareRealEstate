using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HSquare.Web.Models;

/// <summary>One due date of the payment plan of an allotted plot. What is paid is never stored here: see DueLedger.</summary>
public class PlotInstallment
{
    public int Id { get; set; }
    public int PlotSaleId { get; set; }
    [Column(TypeName = "date")]
    public DateTime DueDate { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }
    [StringLength(200)]
    public string Remarks { get; set; }

    public PlotSale PlotSale { get; set; }
}
