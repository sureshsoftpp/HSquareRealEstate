using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HSquare.Web.Models;

/// <summary>How the extra (interest or profit share) of a fund provider is agreed.</summary>
public static class ExtraTypes
{
    public const string Fixed = "Fixed", Borrowed = "PercentBorrowed", Profit = "PercentProfit", PerMonth = "PerMonth", PerYear = "PerYear";

    public static readonly (string Code, string Label)[] All =
    {
        (Fixed, "Fixed amount"), (Borrowed, "% of borrowed amount (one time)"), (Profit, "% of layout profit"), (PerMonth, "Interest % per month"), (PerYear, "Interest % per year")
    };
    /// <summary>The amount changes with time or with the profit.</summary>
    public static bool Varies(string type) => type is Profit or PerMonth or PerYear;
}

/// <summary>A person whose money is used in the layout: a fund provider (the money is borrowed and must be returned), the owner, or a partner.</summary>
public class FinancePerson : IEntity
{
    public int Id { get; set; }

    public int LayoutId { get; set; }

    [Required]
    [StringLength(150)]
    public string PersonName { get; set; }

    /// <summary>One of <see cref="ExtraTypes"/>; null = fixed amount.</summary>
    [StringLength(20)]
    public string ExtraType { get; set; }
    /// <summary>Fixed amount only. What is due for the other types is worked out in FundingLedger.</summary>
    [Column(TypeName = "decimal(18,2)")]
    public decimal ExtraAmountAgreed { get; set; }
    [Column(TypeName = "decimal(7,3)")]
    public decimal ExtraPercent { get; set; }
    /// <summary>The agreed date for returning everything, if any.</summary>
    [Column(TypeName = "date")]
    public DateTime? ReturnBy { get; set; }

    [StringLength(500)]
    public string Remarks { get; set; }

    /// <summary>Set when this person is a partner of the layout: the money is then partner money, not a loan.</summary>
    public int? PartnerId { get; set; }
    public Partner Partner { get; set; }

    /// <summary>The owner's own money, not linked to a partner (yet). It is not borrowed.</summary>
    public bool IsOwn { get; set; }
    /// <summary>A fund provider: the money is borrowed and must be returned.</summary>
    [NotMapped] public bool IsLender => PartnerId == null && !IsOwn;

    public ICollection<FinanceTransaction> Transactions { get; set; }
    [NotMapped] public decimal TotalReceived => Transactions?.Sum(t => t.AmountReceived) ?? 0;
    [NotMapped] public decimal TotalReturned => Transactions?.Sum(t => t.AmountReturned) ?? 0;
    [NotMapped] public decimal NetHeld => TotalReceived - TotalReturned;

    // A return first reduces the borrowed money; what is above it, and every entry marked "only extra", is extra.
    [NotMapped] public decimal PrincipalReturned => Math.Min(TotalReceived, Transactions?.Where(t => !t.IsExtra).Sum(t => t.AmountReturned) ?? 0);
    [NotMapped] public decimal PrincipalBalance => TotalReceived - PrincipalReturned;
    [NotMapped] public decimal ExtraPaid => TotalReturned - PrincipalReturned;
}
