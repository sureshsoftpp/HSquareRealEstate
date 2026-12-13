using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HSquare.Web.Models;

public class BrokerCommissionPayment : IEntity
{
    public int Id { get; set; }
    public int LayoutId { get; set; }
    public int BrokerCommissionId { get; set; }
    [Column(TypeName = "date"), DataType(DataType.Date)] public DateTime Date { get; set; } = DateTime.Today;
    [Column(TypeName = "decimal(18,2)")] public decimal Amount { get; set; }
    [StringLength(100)] public string PaymentMode { get; set; }
    [StringLength(100)] public string Reference { get; set; }
    [StringLength(500)] public string Remarks { get; set; }

    /// <summary>The partner whose own money paid this. Null = joint fund.</summary>
    public int? PartnerId { get; set; }
    public Partner Partner { get; set; }
    public BrokerCommission BrokerCommission { get; set; }
}
