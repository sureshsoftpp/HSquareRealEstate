using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HSquare.Web.Models;

public class OwnerPayment : IEntity
{
    public int Id { get; set; }

    public int LayoutId { get; set; }

    [Column(TypeName = "date")]
    [DataType(DataType.Date)]
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
    public DateTime Date { get; set; } = DateTime.Today;
    [StringLength(100)]
    public string PaymentType { get; set; }
    [StringLength(100)]
    public string PaymentMode { get; set; }
    [StringLength(100)]
    public string ReferenceUtr { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal Amount { get; set; }
    [StringLength(150)]
    public string PaidTo { get; set; }
    [StringLength(150)]
    public string PaidBy { get; set; }
    [StringLength(500)]
    public string Remarks { get; set; }

    /// <summary>The partner whose own money paid this. Null = joint fund.</summary>
    public int? PartnerId { get; set; }
    public Partner Partner { get; set; }
}
