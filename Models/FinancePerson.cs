using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HSquare.Web.Models;

public class FinancePerson : IEntity
{
    public int Id { get; set; }

    public int LayoutId { get; set; }

    [Required]
    [StringLength(150)]
    public string PersonName { get; set; }
    [Column(TypeName = "decimal(18,2)")]
    public decimal ExtraAmountAgreed { get; set; }
    [StringLength(500)]
    public string Remarks { get; set; }

    public ICollection<FinanceTransaction> Transactions { get; set; }
    [NotMapped] public decimal TotalReceived => Transactions?.Sum(t => t.AmountReceived) ?? 0;
    [NotMapped] public decimal TotalReturned => Transactions?.Sum(t => t.AmountReturned) ?? 0;
    // Returned money beyond the principal received is treated as payment of the agreed extra amount.
    [NotMapped] public decimal ExtraPaid => Math.Max(0, TotalReturned - TotalReceived);
    [NotMapped] public decimal BalanceOfExtra => ExtraAmountAgreed - ExtraPaid;
    [NotMapped] public decimal NetHeld => TotalReceived - TotalReturned;
}
