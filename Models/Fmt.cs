using System.Globalization;

namespace HSquare.Web.Models;

public static class Fmt
{
    private static readonly CultureInfo IN = new CultureInfo("en-IN");
    public static string Money(decimal? v) => v.HasValue ? v.Value.ToString("N2", IN) : "";
    /// <summary>Website price: whole rupees, or "Price on request".</summary>
    public static string Price(decimal? v) => v.HasValue ? "₹ " + v.Value.ToString("N0", IN) : "Price on request";
    public static string Num(decimal? v) => v.HasValue ? v.Value.ToString("0.##", IN) : "";
    public static string Cent(decimal? v) => v.HasValue ? v.Value.ToString("0.###", IN) : "";
    public static string Date(DateTime? d) => d.HasValue ? d.Value.ToString("dd-MMM-yyyy") : "";
}
