using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HSquare.Web.Models;

public class FinanceTransaction : IEntity
{
    public int Id { get; set; }

    public int LayoutId { get; set; }

    [Column(TypeName = "date")]
    [DataType(DataType.Date)]
    [DisplayFormat(DataFormatString = "{0:yyyy-MM-dd}", ApplyFormatInEditMode = true)]
    public DateTime Date { get; set; } = DateTime.Today;
    [StringLength(100)]
    public string FundingSource { get; set; }
    public int FinancePersonId { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal AmountReceived { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal AmountReturned { get; set; }
    /// <summary>A return that is only interest / profit share: the borrowed money stays the same.</summary>
    public bool IsExtra { get; set; }
    [StringLength(100)]
    public string TransactionType { get; set; }
    [StringLength(100)]
    public string PaymentMode { get; set; }
    [StringLength(500)]
    public string Remarks { get; set; }

    public FinancePerson FinancePerson { get; set; }
}
