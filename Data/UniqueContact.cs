using System.Text.RegularExpressions;

namespace HSquare.Web.Data;

/// <summary>One existing Customer or Agent, as needed for the duplicate check.</summary>
public record Contact(int Id, string Name, string Mobile);

/// <summary>Name and mobile number must each be unique within a master. Formatting differences do not make a value different.</summary>
public static class UniqueContact
{
    public static Contact SameName(IEnumerable<Contact> all, int id, string name)
    {
        var key = NameKey(name);
        return key == "" ? null : all.FirstOrDefault(c => c.Id != id && NameKey(c.Name) == key);
    }

    public static Contact SameMobile(IEnumerable<Contact> all, int id, string mobile)
    {
        var keys = MobileKeys(mobile);
        return keys.Count == 0 ? null : all.FirstOrDefault(c => c.Id != id && MobileKeys(c.Mobile).Overlaps(keys));
    }

    /// <summary>"  suresh   Kumar" = "Suresh Kumar".</summary>
    private static string NameKey(string s) => Regex.Replace((s ?? "").Trim(), @"\s+", " ").ToUpperInvariant();

    /// <summary>"+91 98765 43210" = "9876543210". The field may hold several numbers separated by , / or ;.</summary>
    private static HashSet<string> MobileKeys(string s) => (s ?? "").Split(',', '/', ';')
        .Select(part => Regex.Replace(part, "[^0-9]", ""))
        .Where(d => d != "")
        .Select(d => d.Length > 10 ? d[^10..] : d)
        .ToHashSet();
}
