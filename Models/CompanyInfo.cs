using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace HSquare.Web.Models;

/// <summary>Our own company: one row for all layouts, edited on the Company Info page. Read it through <see cref="SiteInfo"/>.</summary>
public class CompanyInfo : IValidatableObject
{
    public const int OnlyId = 1;

    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Id { get; set; } = OnlyId;

    [Required(ErrorMessage = "Enter the company name."), StringLength(150)] public string Name { get; set; }
    [StringLength(150)] public string ContactPerson { get; set; }
    [StringLength(50), RegularExpression(PhonePattern, ErrorMessage = "Please check the phone number.")] public string Phone { get; set; }
    [StringLength(50), RegularExpression(PhonePattern, ErrorMessage = "Please check the second phone number.")] public string Phone2 { get; set; }
    [StringLength(50), RegularExpression(PhonePattern, ErrorMessage = "Please check the WhatsApp number.")] public string WhatsApp { get; set; }
    [StringLength(150), EmailAddress(ErrorMessage = "Please check the email address.")] public string Email { get; set; }
    [StringLength(150)] public string Website { get; set; }
    [StringLength(500)] public string Address { get; set; }
    /// <summary>"latitude, longitude" or an address. Null = the map searches for Address.</summary>
    [StringLength(200)] public string MapLocation { get; set; }
    [StringLength(2000)] public string About { get; set; }

    [StringLength(20), RegularExpression(@"\d{2}[A-Z]{5}\d{4}[A-Z][A-Z0-9]{3}", ErrorMessage = "The GST number must have 15 characters, for example 33ABCDE1234F1Z5.")] public string GstNo { get; set; }
    [StringLength(20), RegularExpression(@"[A-Z]{5}\d{4}[A-Z]", ErrorMessage = "The PAN must look like ABCDE1234F.")] public string PanNo { get; set; }

    [StringLength(150)] public string BankName { get; set; }
    [StringLength(150)] public string BankBranch { get; set; }
    [StringLength(150)] public string AccountName { get; set; }
    [StringLength(30), RegularExpression(@"\d{6,20}", ErrorMessage = "The account number must have 6 to 20 digits.")] public string AccountNo { get; set; }
    [StringLength(20), RegularExpression(@"[A-Z]{4}0[A-Z0-9]{6}", ErrorMessage = "The IFSC must have 11 characters, for example SBIN0001234.")] public string Ifsc { get; set; }
    [StringLength(100), RegularExpression(@"[\w.\-]+@[A-Za-z0-9.\-]+", ErrorMessage = "The UPI ID must look like name@bank.")] public string UpiId { get; set; }
    /// <summary>Print the bank details on the customer statement.</summary>
    public bool PrintBank { get; set; } = true;

    [StringLength(100)] public string UpdatedBy { get; set; }
    public DateTime? UpdatedOn { get; set; }

    private const string PhonePattern = @"[+(]?\d[\d\s()\-]{6,18}\d";

    /// <summary>Trims everything, and brings the codes into their usual form. Call before validating.</summary>
    public void Normalize()
    {
        static string T(string s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
        static string Code(string s) => T(s) == null ? null : string.Concat(s.Where(c => !char.IsWhiteSpace(c))).ToUpperInvariant();
        Name = T(Name); ContactPerson = T(ContactPerson); Phone = T(Phone); Phone2 = T(Phone2); WhatsApp = T(WhatsApp); Email = T(Email); Website = T(Website);
        Address = T(Address); MapLocation = T(MapLocation); About = T(About);
        BankName = T(BankName); BankBranch = T(BankBranch); AccountName = T(AccountName); UpiId = T(UpiId);
        GstNo = Code(GstNo); PanNo = Code(PanNo); Ifsc = Code(Ifsc); AccountNo = Code(AccountNo);
    }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (WhatsApp != null && SiteInfo.WhatsAppUrl(WhatsApp) == null) yield return new("Please check the WhatsApp number.", new[] { nameof(WhatsApp) });
        var bank = new[] { BankName, AccountName, AccountNo, Ifsc };
        if ((bank.Any(x => x != null) || BankBranch != null) && bank.Any(x => x == null))
            yield return new("Bank details: enter the bank name, account holder name, account number and IFSC together.", new[] { nameof(BankName) });
    }
}
