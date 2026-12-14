using System.Globalization;

namespace HSquare.Web.Models;

public static class Fmt
{
    private static readonly CultureInfo IN = new CultureInfo("en-IN");
    public static string Money(decimal? v) => v.HasValue ? v.Value.ToString("N2", IN) : "";
    public static string Num(decimal? v) => v.HasValue ? v.Value.ToString("0.##", IN) : "";
    public static string Cent(decimal? v) => v.HasValue ? v.Value.ToString("0.###", IN) : "";
    public static string Date(DateTime? d) => d.HasValue ? d.Value.ToString("dd-MMM-yyyy", CultureInfo.InvariantCulture) : "";

    private static readonly string[] Ones = { "", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten", "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen", "Seventeen", "Eighteen", "Nineteen" };
    private static readonly string[] Tens = { "", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety" };

    /// <summary>"Rupees One Lakh Twenty Five Thousand and Fifty Paise Only" (lakh / crore).</summary>
    public static string Words(decimal amount)
    {
        var paise = (long)Math.Round(Math.Abs(amount) * 100, MidpointRounding.AwayFromZero);
        var rupees = paise / 100;
        paise %= 100;
        var text = rupees > 0 ? "Rupees " + Number(rupees) : "";
        if (paise > 0) text += (text.Length > 0 ? " and " : "") + Number(paise) + " Paise";
        return (text.Length > 0 ? text : "Rupees Zero") + " Only";
    }

    private static string Number(long n)
    {
        if (n < 20) return Ones[n];
        if (n < 100) return (Tens[n / 10] + " " + Ones[n % 10]).Trim();
        foreach (var (size, name) in new[] { (10_000_000L, "Crore"), (100_000L, "Lakh"), (1_000L, "Thousand"), (100L, "Hundred") })
            if (n >= size) return (Number(n / size) + " " + name + " " + Number(n % size)).Trim();
        return "";
    }
}
