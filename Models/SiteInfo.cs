using HSquare.Web.Data;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Models;

/// <summary>
/// The company details for all pages, read once per request. They come from the Company Info page; until that is saved for the first time,
/// from the "Company" section of appsettings.json. Anything left empty is not shown.
/// </summary>
public class SiteInfo
{
    private readonly IConfiguration _config;
    private readonly Lazy<CompanyInfo> _info;

    public SiteInfo(IConfiguration config, AppDbContext db, IFileVersionProvider versions)
    {
        _config = config;
        string Picture(string key, string file) => versions.AddFileVersionToPath("", Get(key) ?? "/images/" + file);
        LogoUrl = Picture("LogoUrl", "logo.svg");
        LogoMarkUrl = Picture("LogoMarkUrl", "logo-mark.svg");
        LogoIconUrl = Picture("LogoIconUrl", "logo-icon.svg");
        _info = new(() => db.CompanyInfos.AsNoTracking().FirstOrDefault() ?? FromSettings());
    }

    private string Get(string key) => _config["Company:" + key] is { } v && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;

    private CompanyInfo FromSettings() => new()
    {
        Name = Get("Name") ?? "H Square Real Estate", Phone = Get("Phone"), WhatsApp = Get("WhatsApp"), Email = Get("Email"),
        Address = Get("Address"), MapLocation = Get("MapLocation"), About = Get("About")
    };

    /// <summary>Everything, with the bank and tax details. Staff pages only: the public website must not show those.</summary>
    public CompanyInfo Company => _info.Value;

    public string Name => Company.Name;
    // The logo addresses have a version number that changes with the file, so a browser never shows an old logo.
    /// <summary>The full logo with the company name in it: all pages, receipt and statement.</summary>
    public string LogoUrl { get; }
    /// <summary>The logo without the name, for the plan print page and the staff pages on a phone.</summary>
    public string LogoMarkUrl { get; }
    /// <summary>The picture on the browser tab.</summary>
    public string LogoIconUrl { get; }
    public string ContactPerson => Company.ContactPerson;
    public string Phone => Company.Phone;
    public string Phone2 => Company.Phone2;
    public string Email => Company.Email;
    public string Address => Company.Address;
    /// <summary>Office position for Google Maps: "latitude, longitude", or the Address when not set.</summary>
    public string MapPlace => Company.MapLocation ?? Address;
    public string About => Company.About;

    /// <summary>https://wa.me/… for the company's WhatsApp number, or null when no number is set.</summary>
    public string WhatsAppBase => WhatsAppUrl(Company.WhatsApp);
    public string WhatsApp(string text) => WhatsAppBase == null ? null : WhatsAppBase + "?text=" + Uri.EscapeDataString(text);

    /// <summary>Opens WhatsApp with a payment reminder ready, or null without a usable mobile number. Nothing is sent until the user presses send there.</summary>
    public string Reminder(Customer c, string layoutName, IEnumerable<string> parts) => WhatsAppUrl(c.Mobile) is { } url
        ? url + "?text=" + Uri.EscapeDataString($"Dear {c.Name},\n{string.Join("\n", parts)}\nLayout: {layoutName}\nPlease make the payment. If you have already paid, please ignore this message.\n- {Name}{(Phone == null ? "" : ", " + Phone)}")
        : null;

    /// <summary>WhatsApp needs the country code: a 10-digit number is taken as Indian (+91).</summary>
    public static string WhatsAppUrl(string number)
    {
        var digits = new string((number ?? "").Where(char.IsDigit).ToArray()).TrimStart('0');
        return digits.Length < 10 ? null : "https://wa.me/" + (digits.Length == 10 ? "91" + digits : digits);
    }
}
