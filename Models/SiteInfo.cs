namespace HSquare.Web.Models;

/// <summary>Company details from the "Company" section of appsettings.json. Anything left empty is not shown on the website.</summary>
public class SiteInfo
{
    private readonly IConfiguration _config;
    public SiteInfo(IConfiguration config) { _config = config; }

    private string Get(string key) => _config["Company:" + key] is { } v && !string.IsNullOrWhiteSpace(v) ? v.Trim() : null;

    public string Name => Get("Name") ?? "H Square Real Estate";
    public string LogoUrl => Get("LogoUrl") ?? "/images/logo.svg";
    public string Phone => Get("Phone");
    public string Email => Get("Email");
    public string Address => Get("Address");
    public string About => Get("About");

    /// <summary>https://wa.me/… for the company's WhatsApp number, or null when no number is set.</summary>
    public string WhatsAppBase => WhatsAppUrl(Get("WhatsApp"));
    public string WhatsApp(string text) => WhatsAppBase == null ? null : WhatsAppBase + "?text=" + Uri.EscapeDataString(text);

    /// <summary>WhatsApp needs the country code: a 10-digit number is taken as Indian (+91).</summary>
    public static string WhatsAppUrl(string number)
    {
        var digits = new string((number ?? "").Where(char.IsDigit).ToArray()).TrimStart('0');
        return digits.Length < 10 ? null : "https://wa.me/" + (digits.Length == 10 ? "91" + digits : digits);
    }
}
