using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HSquare.Web.Models;

public class CustomerTransaction : IEntity
{
    public int Id { get; set; }

    public int LayoutId { get; set; }

    [StringLength(100)]
    public string ReceiptCode { get; set; }
    [Column(TypeName = "date")]
    [DataType(DataType.Date)]
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
    public DateTime Date { get; set; } = DateTime.Today;
    public int CustomerId { get; set; }
    public int? PlotId { get; set; }
    [StringLength(100)]
    public string TransactionType { get; set; }
    [StringLength(100)]
    public string PaymentMode { get; set; }
    [StringLength(100)]
    public string ReferenceUtr { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }
    [StringLength(150)]
    public string ReceivedBy { get; set; }
    [StringLength(500)]
    public string Remarks { get; set; }

    /// <summary>Refunds only: the cancelled booking (PlotSale) this money was returned for.</summary>
    public int? CancelledSaleId { get; set; }

    /// <summary>The partner who keeps this money (or gave the refund). Null = joint fund.</summary>
    public int? PartnerId { get; set; }
    public Partner Partner { get; set; }
    public Customer Customer { get; set; }
    public Plot Plot { get; set; }
}
