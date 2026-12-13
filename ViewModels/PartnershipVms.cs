using System.ComponentModel.DataAnnotations;

namespace HSquare.Web.ViewModels;

public class ShareRow
{
    public int PartnerId { get; set; }
    public decimal? SharePercent { get; set; }
}

public class SharesForm
{
    public List<ShareRow> Rows { get; set; } = new();
}

/// <summary>Money a partner pays into the project, or takes out of it. Stored in Project Funding.</summary>
public class PartnerMoneyForm
{
    [Range(1, int.MaxValue, ErrorMessage = "Select a partner.")] public int PartnerId { get; set; }
    /// <summary>False = paid in by the partner, true = paid out to the partner.</summary>
    public bool PaidOut { get; set; }
    [DataType(DataType.Date)] public DateTime Date { get; set; } = DateTime.Today;
    [Required(ErrorMessage = "Enter the amount."), Range(0.01, 9999999999999, ErrorMessage = "Enter an amount greater than zero.")] public decimal? Amount { get; set; }
    [StringLength(100)] public string PaymentMode { get; set; }
    [StringLength(500)] public string Remarks { get; set; }
}
