using HSquare.Web.Models;

namespace HSquare.Web.Data;

/// <summary>What a fund provider still has to get back on a date.</summary>
public class FundingPosition
{
    public FinancePerson Person { get; init; }
    public DateTime AsOf { get; init; }
    /// <summary>The whole extra up to the date, paid or not.</summary>
    public decimal ExtraDue { get; init; }

    public decimal ExtraBalance => Math.Max(0, ExtraDue - Person.ExtraPaid);
    public decimal ToReturn => Person.PrincipalBalance + ExtraBalance;
    /// <summary>Extra paid above what is due.</summary>
    public decimal Excess => Math.Max(0, Person.ExtraPaid - ExtraDue);
    public bool Overdue => ToReturn > 0 && Person.ReturnBy < AsOf;
}

/// <summary>The single place where the extra (interest or profit share) of a fund provider is worked out.</summary>
public static class FundingLedger
{
    /// <param name="profit">Layout profit before any extra paid to fund providers, so that the extra does not reduce itself.</param>
    public static FundingPosition Position(FinancePerson p, decimal profit, DateTime asOf) => new()
    {
        Person = p, AsOf = asOf,
        ExtraDue = !p.IsLender ? 0 : Math.Round(p.ExtraType switch
        {
            ExtraTypes.Borrowed => p.TotalReceived * p.ExtraPercent / 100,
            ExtraTypes.Profit => Math.Max(0, profit) * p.ExtraPercent / 100,
            ExtraTypes.PerMonth => PrincipalTime(p, asOf, Months) * p.ExtraPercent / 100,
            ExtraTypes.PerYear => PrincipalTime(p, asOf, Years) * p.ExtraPercent / 100,
            _ => p.ExtraAmountAgreed
        }, 2, MidpointRounding.AwayFromZero)
    };

    /// <summary>Simple interest base: the borrowed money still held × time, added up between the dates on which it changed.</summary>
    private static decimal PrincipalTime(FinancePerson p, DateTime asOf, Func<DateTime, DateTime, decimal> time)
    {
        decimal total = 0, principal = 0;
        DateTime? from = null;
        foreach (var day in (p.Transactions ?? new List<FinanceTransaction>()).Where(t => !t.IsExtra && t.Date.Date <= asOf.Date).GroupBy(t => t.Date.Date).OrderBy(g => g.Key))
        {
            if (from != null) total += principal * time(from.Value, day.Key);
            principal = Math.Max(0, principal + day.Sum(t => t.AmountReceived - t.AmountReturned));
            from = day.Key;
        }
        return from == null ? 0 : total + principal * time(from.Value, asOf.Date);
    }

    /// <summary>The extra paid, entry by entry; the sum is always <see cref="FinancePerson.ExtraPaid"/>. A return above the borrowed money is extra from that entry on.</summary>
    public static IEnumerable<(FinanceTransaction Entry, decimal Extra)> ExtraEntries(FinancePerson p)
    {
        var principal = p.TotalReceived;
        foreach (var t in (p.Transactions ?? new List<FinanceTransaction>()).Where(t => t.AmountReturned != 0).OrderBy(t => t.Date).ThenBy(t => t.Id))
        {
            var extra = t.AmountReturned;
            if (!t.IsExtra)
            {
                var part = Math.Min(principal, t.AmountReturned);
                principal -= part;
                extra -= part;
            }
            if (extra != 0) yield return (t, extra);
        }
    }

    /// <summary>Full calendar months, and the remaining days as a part of 30.</summary>
    public static decimal Months(DateTime from, DateTime to)
    {
        var n = 0;
        while (from.AddMonths(n + 1) <= to) n++;
        return n + Math.Min(1m, (to - from.AddMonths(n)).Days / 30m);
    }

    /// <summary>Full calendar years, and the remaining days as a part of 365.</summary>
    public static decimal Years(DateTime from, DateTime to)
    {
        var n = 0;
        while (from.AddYears(n + 1) <= to) n++;
        return n + Math.Min(1m, (to - from.AddYears(n)).Days / 365m);
    }

    /// <summary>"1.5% per month" and so on; null for a fixed amount.</summary>
    public static string Terms(FinancePerson p)
    {
        var percent = Fmt.Cent(p.ExtraPercent) + "%";
        return p.ExtraType switch
        {
            ExtraTypes.Borrowed => percent + " of borrowed", ExtraTypes.Profit => percent + " of profit",
            ExtraTypes.PerMonth => percent + " per month", ExtraTypes.PerYear => percent + " per year", _ => null
        };
    }
}
