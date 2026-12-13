using System.ComponentModel.DataAnnotations;
using HSquare.Web.Data;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace HSquare.Web.ViewModels;

/// <summary>The Project Funding page: fund providers, own money, all entries, and at most one open form.</summary>
public class FundingPage
{
    /// <summary>People the project borrowed from. The money must be returned.</summary>
    public List<FundingPosition> Lenders { get; set; } = new();
    /// <summary>The owner and partners of the layout: not borrowed. A partner's balance is worked out under Partnership.</summary>
    public List<FinancePerson> OwnPeople { get; set; } = new();
    public List<FinanceTransaction> Entries { get; set; } = new();
    /// <summary>Set when only the entries of one person are shown.</summary>
    public FinancePerson Filter { get; set; }
    public SelectList PartnerOptions { get; set; }

    public decimal Income { get; set; }
    public decimal Expense { get; set; }
    public decimal Profit => Income - Expense;

    public FundingEntryForm Entry { get; set; }
    public FundingPersonForm Person { get; set; }
}

/// <summary>The extra agreed with a fund provider, and the date for returning the money.</summary>
public class FundingTerms : IValidatableObject
{
    public string ExtraType { get; set; } = ExtraTypes.Fixed;
    /// <summary>An amount for <see cref="ExtraTypes.Fixed"/>, otherwise a percentage.</summary>
    [Range(0, 999999999999, ErrorMessage = "The extra agreed cannot be below 0.")]
    public decimal? Extra { get; set; }
    public DateTime? ReturnBy { get; set; }

    public FundingTerms() { }
    public FundingTerms(FinancePerson p)
    {
        ExtraType = p.ExtraType ?? ExtraTypes.Fixed;
        Extra = ExtraType == ExtraTypes.Fixed ? p.ExtraAmountAgreed : p.ExtraPercent;
        ReturnBy = p.ReturnBy;
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext _)
    {
        if (ExtraTypes.All.All(t => t.Code != ExtraType)) yield return new ValidationResult("Select how the extra is agreed.");
        else if (ExtraType != ExtraTypes.Fixed && (Extra > 100 || decimal.Round(Extra ?? 0, 3) != (Extra ?? 0))) yield return new ValidationResult("Enter a percentage from 0 to 100, with at most 3 decimals.");
    }

    public void CopyTo(FinancePerson p)
    {
        var isFixed = ExtraType == ExtraTypes.Fixed;
        p.ExtraType = ExtraType;
        p.ExtraAmountAgreed = isFixed ? Extra ?? 0 : 0;
        p.ExtraPercent = isFixed ? 0 : Extra ?? 0;
        p.ReturnBy = ReturnBy;
    }
}

/// <summary>Money received from, or returned to, a funding person.</summary>
public class FundingEntryForm
{
    public const int NewPerson = 0;

    public int Id { get; set; }
    public bool Returned { get; set; }
    /// <summary>A return that is only interest / profit share.</summary>
    public bool IsExtra { get; set; }
    /// <summary><see cref="NewPerson"/> = add <see cref="NewName"/>.</summary>
    [Required(ErrorMessage = "Select the fund provider.")]
    public int? PersonId { get; set; }
    [StringLength(150)]
    public string NewName { get; set; }
    public bool NewIsOwn { get; set; }
    /// <summary>For a new fund provider.</summary>
    public FundingTerms Terms { get; set; } = new();
    public DateTime Date { get; set; } = DateTime.Today;
    [Required(ErrorMessage = "Enter the amount."), Range(0.01, 999999999999, ErrorMessage = "Enter an amount above 0.")]
    public decimal? Amount { get; set; }
    [StringLength(100)]
    public string FundingSource { get; set; }
    [StringLength(100)]
    public string PaymentMode { get; set; }
    [StringLength(500)]
    public string Remarks { get; set; }
}

public class FundingPersonForm
{
    public const string Borrowed = "borrowed", Own = "own";

    public int Id { get; set; }
    [Required(ErrorMessage = "Enter the name."), StringLength(150)]
    public string Name { get; set; }
    /// <summary><see cref="Borrowed"/>, <see cref="Own"/>, or the id of a partner of the layout.</summary>
    public string Kind { get; set; } = Borrowed;
    public FundingTerms Terms { get; set; } = new();
    /// <summary>First day of borrowing, for the "after 1 year" buttons.</summary>
    public DateTime? Since { get; set; }
    [StringLength(500)]
    public string Remarks { get; set; }
}
